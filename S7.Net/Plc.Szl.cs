using System;
using System.IO;
using S7.Net.Helper;

namespace S7.Net;

partial class Plc
{
    private const byte SzlFunctionGroupCpuFunctions = 0x04;
    private const byte SzlSubFunctionReadSzl = 0x01;

    /// <summary>
    /// The maximum number of fragments of the response to a single SZL read. Protects against a PLC
    /// that never marks a fragment as the last one.
    /// </summary>
    internal const int MaxSzlFragments = 256;

    private static byte[] BuildSzlContinuationRequest(byte sequenceNumber)
    {
        const byte syntaxIdExtendedParameter = 0x12;
        const byte userDataTypeRequest = 0x4;

        var stream = new MemoryStream();

        WriteUserDataHeader(stream, 12, 4);

        // Parameter head
        stream.Write(new byte[] { 0x00, 0x01, 0x12 });
        // Parameter length
        stream.WriteByte(0x08);
        // Syntax ID of the extended parameter, with data unit reference, last data unit and error code
        stream.WriteByte(syntaxIdExtendedParameter);
        // Type / function group
        stream.WriteByte((byte)(userDataTypeRequest << 4 | SzlFunctionGroupCpuFunctions));
        // Subfunction
        stream.WriteByte(SzlSubFunctionReadSzl);
        // Sequence number of the previous response
        stream.WriteByte(sequenceNumber);
        // Data unit reference, last data unit, error code
        stream.Write(new byte[] { 0x00, 0x00, 0x00, 0x00 });

        // Data: return code, transport size, length
        stream.Write(new byte[] { 0x0a, 0x00, 0x00, 0x00 });

        stream.SetLength(stream.Position);
        return stream.ToArray();
    }

    private static ushort GetWordAt(byte[] buffer, int offset)
    {
        return (ushort)(buffer[offset] << 8 | buffer[offset + 1]);
    }

    /// <summary>
    /// Collects the fragments of the response to an SZL read.
    /// </summary>
    private class SzlResponse
    {
        private const int MessageTypeOffset = 1;
        private const int ParameterLengthOffset = 6;
        private const int HeaderErrorClassOffset = 10;
        private const int HeaderErrorCodeOffset = 11;
        private const int AckHeaderLength = 12;
        private const int UserDataParameterLength = 12;
        private const int SequenceNumberOffset = 17;
        private const int LastDataUnitOffset = 19;
        private const int DataLengthOffset = UserDataResultOffset + 2;
        private const int DataOffset = DataLengthOffset + 2;
        private const int SzlHeaderLength = 8;
        private const byte MessageTypeAck = 0x02;
        private const byte MessageTypeAckData = 0x03;
        private const byte MessageTypeUserData = 0x07;

        /// <summary>
        /// The record count that some CPUs send in the SZL header of a fragmented response instead of the
        /// number of records.
        /// </summary>
        private const int UnknownRecordCount = 0xFFFF;

        private readonly ushort szlId;
        private readonly ushort szlIndex;
        private readonly MemoryStream recordData = new MemoryStream();
        private int fragmentCount;
        private int recordLength;
        private int recordCount;

        public SzlResponse(ushort szlId, ushort szlIndex)
        {
            this.szlId = szlId;
            this.szlIndex = szlIndex;
        }

        /// <summary>
        /// Gets a value indicating whether the last fragment of the response was received.
        /// </summary>
        public bool IsComplete { get; private set; }

        /// <summary>
        /// Gets the sequence number of the last fragment received, which is used to request the next fragment.
        /// </summary>
        public byte SequenceNumber { get; private set; }

        public void AddFragment(byte[] message)
        {
            if (message.Length < AckHeaderLength)
            {
                throw Error(ErrorCode.WrongNumberReceivedBytes,
                    $"Received {message.Length} bytes, expected at least {AckHeaderLength} bytes.");
            }

            // A PLC that rejects the request may reply with an acknowledgement instead of user data, with the
            // error class and code in the header.
            var messageType = message[MessageTypeOffset];
            if (messageType == MessageTypeAck || messageType == MessageTypeAckData)
            {
                throw Error(ErrorCode.ReadData,
                    $"The PLC returned error class 0x{message[HeaderErrorClassOffset]:X2} and error code 0x{message[HeaderErrorCodeOffset]:X2}.");
            }

            if (messageType != MessageTypeUserData)
            {
                throw Error(ErrorCode.ReadData,
                    $"Unexpected message type 0x{messageType:X2}, expected user data (0x{MessageTypeUserData:X2}).");
            }

            if (message.Length < UserDataResultOffset)
            {
                throw Error(ErrorCode.WrongNumberReceivedBytes,
                    $"Received {message.Length} bytes, expected at least {UserDataResultOffset} bytes.");
            }

            var parameterLength = GetWordAt(message, ParameterLengthOffset);
            if (parameterLength != UserDataParameterLength)
            {
                throw Error(ErrorCode.WrongNumberReceivedBytes,
                    $"Unexpected parameter length {parameterLength}, expected {UserDataParameterLength}.");
            }

            var errorCode = GetWordAt(message, PduErrOffset);
            if (errorCode != 0)
            {
                throw Error(ErrorCode.ReadData, $"The PLC returned error code 0x{errorCode:X4}.");
            }

            if (message.Length < DataOffset)
            {
                throw Error(ErrorCode.WrongNumberReceivedBytes,
                    $"Received {message.Length} bytes, expected at least {DataOffset} bytes.");
            }

            var returnCode = message[UserDataResultOffset];
            if (returnCode != 0xff)
            {
                throw Error(ErrorCode.ReadData, $"The PLC returned return code 0x{returnCode:X2}, expected 0xFF.");
            }

            var offset = DataOffset;
            int length = GetWordAt(message, DataLengthOffset);
            if (message.Length < offset + length)
            {
                throw Error(ErrorCode.WrongNumberReceivedBytes,
                    $"Received {message.Length} bytes, expected {offset + length} bytes.");
            }

            // Only the first fragment starts with the SZL header
            if (fragmentCount == 0)
            {
                if (length < SzlHeaderLength)
                {
                    throw Error(ErrorCode.WrongNumberReceivedBytes,
                        $"Received {length} bytes of data, expected at least the SZL header of {SzlHeaderLength} bytes.");
                }

                recordLength = GetWordAt(message, offset + 4);
                recordCount = GetWordAt(message, offset + 6);
                offset += SzlHeaderLength;
                length -= SzlHeaderLength;
            }

            var expectedLength = (long)recordLength * recordCount;
            if (recordData.Length + length > expectedLength)
            {
                throw Error(ErrorCode.WrongNumberReceivedBytes,
                    $"Received more than {expectedLength} bytes of data records (record length {recordLength}, record count {recordCount}).");
            }

            recordData.Write(message, offset, length);
            fragmentCount++;
            SequenceNumber = message[SequenceNumberOffset];
            IsComplete = message[LastDataUnitOffset] == 0x00;

            if (IsComplete)
            {
                if (recordCount == UnknownRecordCount)
                {
                    if (recordLength == 0 || recordData.Length % recordLength != 0)
                    {
                        throw Error(ErrorCode.WrongNumberReceivedBytes,
                            $"Received {recordData.Length} bytes of data records, which cannot be split into records of {recordLength} bytes (record count 0x{UnknownRecordCount:X4}).");
                    }

                    recordCount = (int)(recordData.Length / recordLength);
                }
                else if (recordData.Length != expectedLength)
                {
                    throw Error(ErrorCode.WrongNumberReceivedBytes,
                        $"Received {recordData.Length} bytes of data records, expected {expectedLength} bytes (record length {recordLength}, record count {recordCount}).");
                }
            }
            else if (fragmentCount == MaxSzlFragments)
            {
                throw Error(ErrorCode.ReadData, $"The last fragment was not received within {MaxSzlFragments} fragments.");
            }
        }

        public byte[][] GetRecords()
        {
            var data = recordData.ToArray();
            var result = new byte[recordCount][];
            for (var i = 0; i < recordCount; i++)
            {
                result[i] = new byte[recordLength];
                Array.Copy(data, i * recordLength, result[i], 0, recordLength);
            }

            return result;
        }

        private PlcException Error(ErrorCode errorCode, string message)
        {
            return new PlcException(errorCode, $"Failed to read SZL-ID 0x{szlId:X4}, index 0x{szlIndex:X4}: {message}");
        }
    }
}
