using System.Linq;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using S7.Net.Protocol;

namespace S7.Net.UnitTest.CommunicationTests;

[TestClass]
public class ReadSzl
{
    [TestMethod, Timeout(1000)]
    public async Task Read_Szl_Single_Fragment()
    {
        var cs = new CommunicationSequence {
            ConnectionOpenTemplates.ConnectionRequestConfirm,
            ConnectionOpenTemplates.CommunicationSetup,
            {
                SzlTemplates.ReadSzlRequest,
                """
                    // TPKT
                    03 00 00 8f

                    // COTP
                    02 f0 80

                    // S7 SZL response
                    32 07 00 00 PDU1 PDU2 00 0c 00 72
                    // Parameter, sequence number 03, last data unit
                    00 01 12 08 12 84 01 03 00 00 00 00
                    // Data, length 110
                    ff 09 00 6e
                    // SZL-ID 0x001C, index 0x0000, record length 34, 3 records
                    00 1c 00 00 00 22 00 03
                    // Record 0x0001
                    00 01
                    53 49 4d 41 54 49 43 20 33 30 30 28 31 29 00 00
                    00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00
                    // Record 0x0002
                    00 02
                    43 50 55 20 33 31 37 2d 32 20 50 4e 2f 44 50 00
                    00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00
                    // Record 0x0007
                    00 07
                    43 50 55 20 33 31 37 2d 32 20 50 4e 2f 44 50 00
                    00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00
                """
            }
        };

        async Task Client(int port)
        {
            var conn = new Plc(IPAddress.Loopback.ToString(), port, new TsapPair(new Tsap(1, 2), new Tsap(3, 4)));
            await conn.OpenAsync();
            var records = await conn.ReadSzlAsync(0x001C, 0);

            AssertRecords(records);
            conn.Close();
        }

        await Task.WhenAll(cs.Serve(out var port), Client(port));
    }

    [TestMethod, Timeout(1000)]
    public async Task Read_Szl_Two_Fragments()
    {
        var cs = CreateTwoFragmentSequence();

        async Task Client(int port)
        {
            var conn = new Plc(IPAddress.Loopback.ToString(), port, new TsapPair(new Tsap(1, 2), new Tsap(3, 4)));
            await conn.OpenAsync();
            var records = await conn.ReadSzlAsync(0x001C, 0);

            AssertRecords(records);
            conn.Close();
        }

        await Task.WhenAll(cs.Serve(out var port), Client(port));
    }

    [TestMethod, Timeout(1000)]
    public async Task Read_Szl_Two_Fragments_Sync()
    {
        var cs = CreateTwoFragmentSequence();

        void Client(int port)
        {
            var conn = new Plc(IPAddress.Loopback.ToString(), port, new TsapPair(new Tsap(1, 2), new Tsap(3, 4)));
            conn.Open();
            var records = conn.ReadSzl(0x001C, 0);

            AssertRecords(records);
            conn.Close();
        }

        await Task.WhenAll(cs.Serve(out var port), Task.Run(() => Client(port)));
    }

    [TestMethod, Timeout(1000)]
    public async Task Read_Szl_Connection_Closed_Between_Fragments()
    {
        var cs = CreateSequenceClosedAfterFirstFragment();

        async Task Client(int port)
        {
            var conn = new Plc(IPAddress.Loopback.ToString(), port, new TsapPair(new Tsap(1, 2), new Tsap(3, 4)));
            await conn.OpenAsync();
            var exception = await Assert.ThrowsExceptionAsync<PlcException>(() => conn.ReadSzlAsync(0x001C, 0));

            AssertTransportError(exception);
            conn.Close();
        }

        await Task.WhenAll(cs.Serve(out var port), Client(port));
    }

    [TestMethod, Timeout(1000)]
    public async Task Read_Szl_Connection_Closed_Between_Fragments_Sync()
    {
        var cs = CreateSequenceClosedAfterFirstFragment();

        void Client(int port)
        {
            var conn = new Plc(IPAddress.Loopback.ToString(), port, new TsapPair(new Tsap(1, 2), new Tsap(3, 4)));
            conn.Open();
            var exception = Assert.ThrowsException<PlcException>(() => conn.ReadSzl(0x001C, 0));

            AssertTransportError(exception);
            conn.Close();
        }

        await Task.WhenAll(cs.Serve(out var port), Task.Run(() => Client(port)));
    }

    [TestMethod, Timeout(1000)]
    public async Task Read_Szl_Three_Fragments()
    {
        var cs = new CommunicationSequence {
            ConnectionOpenTemplates.ConnectionRequestConfirm,
            ConnectionOpenTemplates.CommunicationSetup,
            {
                SzlTemplates.ReadSzlRequest,
                """
                    // TPKT
                    03 00 00 3d

                    // COTP
                    02 f0 80

                    // S7 SZL response
                    32 07 00 00 PDU1 PDU2 00 0c 00 20
                    // Parameter, sequence number 05, data unit reference 2c, more data units follow
                    00 01 12 08 12 84 01 05 2c 01 00 00
                    // Data, length 28
                    ff 09 00 1c
                    // SZL-ID 0x001C, index 0x0000, record length 34, 3 records
                    00 1c 00 00 00 22 00 03
                    // Record 0x0001, first 20 bytes
                    00 01
                    53 49 4d 41 54 49 43 20 33 30 30 28 31 29 00 00
                    00 00
                """
            },
            {
                SzlTemplates.ContinuationRequest("05"),
                """
                    // TPKT
                    03 00 00 49

                    // COTP
                    02 f0 80

                    // S7 SZL response
                    32 07 00 00 PDU1 PDU2 00 0c 00 2c
                    // Parameter, sequence number 06, data unit reference 2c, more data units follow
                    00 01 12 08 12 84 01 06 2c 01 00 00
                    // Data, length 40
                    ff 09 00 28
                    // Record 0x0001, remaining 14 bytes
                    00 00 00 00 00 00 00 00 00 00 00 00 00 00
                    // Record 0x0002, first 26 bytes
                    00 02
                    43 50 55 20 33 31 37 2d 32 20 50 4e 2f 44 50 00
                    00 00 00 00 00 00 00 00
                """
            },
            {
                // The sequence number is taken from the previous response
                SzlTemplates.ContinuationRequest("06"),
                """
                    // TPKT
                    03 00 00 4b

                    // COTP
                    02 f0 80

                    // S7 SZL response
                    32 07 00 00 PDU1 PDU2 00 0c 00 2e
                    // Parameter, sequence number 07, data unit reference 2c, last data unit
                    00 01 12 08 12 84 01 07 2c 00 00 00
                    // Data, length 42
                    ff 09 00 2a
                    // Record 0x0002, remaining 8 bytes
                    00 00 00 00 00 00 00 00
                    // Record 0x0007
                    00 07
                    43 50 55 20 33 31 37 2d 32 20 50 4e 2f 44 50 00
                    00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00
                """
            }
        };

        async Task Client(int port)
        {
            var conn = new Plc(IPAddress.Loopback.ToString(), port, new TsapPair(new Tsap(1, 2), new Tsap(3, 4)));
            await conn.OpenAsync();
            var records = await conn.ReadSzlAsync(0x001C, 0);

            AssertRecords(records);
            conn.Close();
        }

        await Task.WhenAll(cs.Serve(out var port), Client(port));
    }

    [TestMethod, Timeout(1000)]
    public async Task Read_Szl_Record_Count_FFFF()
    {
        // Some CPUs send 0xFFFF as the record count of a fragmented response, the records are counted instead
        var cs = CreateTwoFragmentSequence(recordCount: "ff ff");

        async Task Client(int port)
        {
            var conn = new Plc(IPAddress.Loopback.ToString(), port, new TsapPair(new Tsap(1, 2), new Tsap(3, 4)));
            await conn.OpenAsync();
            var records = await conn.ReadSzlAsync(0x001C, 0);

            AssertRecords(records);
            conn.Close();
        }

        await Task.WhenAll(cs.Serve(out var port), Client(port));
    }

    [TestMethod, Timeout(1000)]
    public async Task Read_Szl_Record_Length_From_Header()
    {
        // The entries of the diagnostic buffer are 20 bytes long
        var cs = new CommunicationSequence {
            ConnectionOpenTemplates.ConnectionRequestConfirm,
            ConnectionOpenTemplates.CommunicationSetup,
            {
                """
                    // TPKT
                    03 00 00 21

                    // COTP
                    02 f0 80

                    // S7 SZL read, SZL-ID 0x00A0, index 0x0000
                    32 07 00 00 PDU1 PDU2 00 08 00 08 00 01 12 04 11 44
                    01 00 ff 09 00 04 00 a0 00 00
                """,
                """
                    // TPKT
                    03 00 00 51

                    // COTP
                    02 f0 80

                    // S7 SZL response
                    32 07 00 00 PDU1 PDU2 00 0c 00 34
                    // Parameter, last data unit
                    00 01 12 08 12 84 01 01 00 00 00 00
                    // Data, length 48
                    ff 09 00 30
                    // SZL-ID 0x00A0, index 0x0000, record length 20, 2 records
                    00 a0 00 00 00 14 00 02
                    // Entry with event ID 0x4302, event information and time stamp
                    43 02 00 00 00 00 00 00 00 00 00 00
                    14 08 20 11 59 43 91 24
                    // Entry with event ID 0x4301, event information and time stamp
                    43 01 00 00 00 00 00 00 00 00 00 00
                    14 08 20 11 59 40 12 34
                """
            }
        };

        async Task Client(int port)
        {
            var conn = new Plc(IPAddress.Loopback.ToString(), port, new TsapPair(new Tsap(1, 2), new Tsap(3, 4)));
            await conn.OpenAsync();
            var records = await conn.ReadSzlAsync(0x00A0, 0);

            Assert.AreEqual(2, records.Length);
            CollectionAssert.AreEqual(new byte[] {
                0x43, 0x02, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
                0x14, 0x08, 0x20, 0x11, 0x59, 0x43, 0x91, 0x24
            }, records[0]);
            CollectionAssert.AreEqual(new byte[] {
                0x43, 0x01, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
                0x14, 0x08, 0x20, 0x11, 0x59, 0x40, 0x12, 0x34
            }, records[1]);
            conn.Close();
        }

        await Task.WhenAll(cs.Serve(out var port), Client(port));
    }

    [TestMethod, Timeout(1000)]
    public Task Read_Szl_Ack_Header_Error() => AssertReadSzlThrowsPlcException("""
        // TPKT
        03 00 00 13

        // COTP
        02 f0 80

        // S7 ack without parameter and data, with error class 81 and error code 04
        32 02 00 00 PDU1 PDU2 00 00 00 00 81 04
    """, ErrorCode.ReadData, "The PLC returned error class 0x81 and error code 0x04");

    [TestMethod, Timeout(1000)]
    public Task Read_Szl_Ack_Data_Header_Error() => AssertReadSzlThrowsPlcException("""
        // TPKT
        03 00 00 13

        // COTP
        02 f0 80

        // S7 ack data without parameter and data, with error class 81 and error code 04
        32 03 00 00 PDU1 PDU2 00 00 00 00 81 04
    """, ErrorCode.ReadData, "The PLC returned error class 0x81 and error code 0x04");

    [TestMethod, Timeout(1000)]
    public Task Read_Szl_Ack_Truncated() => AssertReadSzlThrowsPlcException("""
        // TPKT
        03 00 00 11

        // COTP
        02 f0 80

        // S7 ack that ends before the error class and code
        32 02 00 00 PDU1 PDU2 00 00 00 00
    """, ErrorCode.WrongNumberReceivedBytes, "Received 10 bytes, expected at least 12 bytes");

    [TestMethod, Timeout(1000)]
    public Task Read_Szl_Unexpected_Message_Type() => AssertReadSzlThrowsPlcException("""
        // TPKT
        03 00 00 4b

        // COTP
        02 f0 80

        // S7 SZL response with message type 01 (job request) instead of 07 (user data)
        32 01 00 00 PDU1 PDU2 00 0c 00 2e
        // Parameter, last data unit
        00 01 12 08 12 84 01 01 00 00 00 00
        ff 09 00 2a
        // Record length 34, 1 record
        00 1c 00 00 00 22 00 01
        // Record 0x0001
        00 01
        53 49 4d 41 54 49 43 20 33 30 30 28 31 29 00 00
        00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00
    """, ErrorCode.ReadData, "Unexpected message type 0x01");

    [TestMethod, Timeout(1000)]
    public Task Read_Szl_Rejected_By_Plc() => AssertReadSzlThrowsPlcException("""
        // TPKT
        03 00 00 21

        // COTP
        02 f0 80

        // S7 SZL response
        32 07 00 00 PDU1 PDU2 00 0c 00 04
        // Parameter, error code 0xd401
        00 01 12 08 12 84 01 01 00 00 d4 01
        // Data, return code 0x0a, no data
        0a 00 00 00
    """, ErrorCode.ReadData, "error code 0xD401");

    [TestMethod, Timeout(1000)]
    public Task Read_Szl_Return_Code_Not_Success() => AssertReadSzlThrowsPlcException("""
        // TPKT
        03 00 00 21

        // COTP
        02 f0 80

        // S7 SZL response
        32 07 00 00 PDU1 PDU2 00 0c 00 04
        // Parameter, no error
        00 01 12 08 12 84 01 01 00 00 00 00
        // Data, return code 0x0a, no data
        0a 00 00 00
    """, ErrorCode.ReadData, "return code 0x0A");

    [TestMethod, Timeout(1000)]
    public Task Read_Szl_Response_Too_Short() => AssertReadSzlThrowsPlcException("""
        // TPKT
        03 00 00 1b

        // COTP
        02 f0 80

        // S7 SZL response, parameter ends before the error code
        32 07 00 00 PDU1 PDU2 00 0c 00 04
        00 01 12 08 12 84 01 01 00 00
    """, ErrorCode.WrongNumberReceivedBytes, "Received 20 bytes, expected at least 22 bytes");

    [TestMethod, Timeout(1000)]
    public Task Read_Szl_Unexpected_Parameter_Length() => AssertReadSzlThrowsPlcException("""
        // TPKT
        03 00 00 29

        // COTP
        02 f0 80

        // S7 SZL response
        32 07 00 00 PDU1 PDU2 00 08 00 10
        // Parameter of 8 bytes, without data unit reference, last data unit and error code
        00 01 12 04 12 84 01 01
        // Data that looks like a valid response when read at the offsets of a 12 byte parameter
        ff 00 00 00 ff 09 00 08
        00 1c 00 00 00 22 00 00
    """, ErrorCode.WrongNumberReceivedBytes, "parameter length 8");

    [TestMethod, Timeout(1000)]
    public Task Read_Szl_Data_Truncated() => AssertReadSzlThrowsPlcException("""
        // TPKT
        03 00 00 35

        // COTP
        02 f0 80

        // S7 SZL response
        32 07 00 00 PDU1 PDU2 00 0c 00 38
        00 01 12 08 12 84 01 01 00 00 00 00
        // Data, length 52, but only 20 bytes follow
        ff 09 00 34
        00 1c 00 00 00 22 00 03
        00 01 53 49 4d 41 54 49 43 20 33 30
    """, ErrorCode.WrongNumberReceivedBytes, "Received 46 bytes, expected 78 bytes");

    [TestMethod, Timeout(1000)]
    public Task Read_Szl_Header_Missing() => AssertReadSzlThrowsPlcException("""
        // TPKT
        03 00 00 25

        // COTP
        02 f0 80

        // S7 SZL response
        32 07 00 00 PDU1 PDU2 00 0c 00 08
        00 01 12 08 12 84 01 01 00 00 00 00
        // Data, length 4: SZL-ID and index only
        ff 09 00 04
        00 1c 00 00
    """, ErrorCode.WrongNumberReceivedBytes, "expected at least the SZL header of 8 bytes");

    [TestMethod, Timeout(1000)]
    public Task Read_Szl_Fewer_Records_Than_Announced() => AssertReadSzlThrowsPlcException("""
        // TPKT
        03 00 00 4b

        // COTP
        02 f0 80

        // S7 SZL response
        32 07 00 00 PDU1 PDU2 00 0c 00 2e
        // Parameter, last data unit
        00 01 12 08 12 84 01 01 00 00 00 00
        ff 09 00 2a
        // Record length 34, 2 records
        00 1c 00 00 00 22 00 02
        // Record 0x0001, the only record
        00 01
        53 49 4d 41 54 49 43 20 33 30 30 28 31 29 00 00
        00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00
    """, ErrorCode.WrongNumberReceivedBytes, "Received 34 bytes of data records, expected 68 bytes");

    [TestMethod, Timeout(1000)]
    public Task Read_Szl_More_Data_Than_Announced() => AssertReadSzlThrowsPlcException("""
        // TPKT
        03 00 00 4d

        // COTP
        02 f0 80

        // S7 SZL response
        32 07 00 00 PDU1 PDU2 00 0c 00 30
        00 01 12 08 12 84 01 01 00 00 00 00
        ff 09 00 2c
        // Record length 34, 1 record
        00 1c 00 00 00 22 00 01
        // Record 0x0001
        00 01
        53 49 4d 41 54 49 43 20 33 30 30 28 31 29 00 00
        00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00
        // Start of another record
        00 02
    """, ErrorCode.WrongNumberReceivedBytes, "Received more than 34 bytes of data records");

    [TestMethod, Timeout(1000)]
    public Task Read_Szl_Record_Count_FFFF_Partial_Record() => AssertReadSzlThrowsPlcException("""
        // TPKT
        03 00 00 4d

        // COTP
        02 f0 80

        // S7 SZL response
        32 07 00 00 PDU1 PDU2 00 0c 00 30
        00 01 12 08 12 84 01 01 00 00 00 00
        ff 09 00 2c
        // Record length 34, record count ffff
        00 1c 00 00 00 22 ff ff
        // Record 0x0001
        00 01
        53 49 4d 41 54 49 43 20 33 30 30 28 31 29 00 00
        00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00
        // Start of another record
        00 02
    """, ErrorCode.WrongNumberReceivedBytes,
        "Received 36 bytes of data records, which cannot be split into records of 34 bytes");

    [TestMethod, Timeout(1000)]
    public Task Read_Szl_Record_Count_FFFF_Record_Length_Zero() => AssertReadSzlThrowsPlcException("""
        // TPKT
        03 00 00 29

        // COTP
        02 f0 80

        // S7 SZL response
        32 07 00 00 PDU1 PDU2 00 0c 00 0c
        00 01 12 08 12 84 01 01 00 00 00 00
        ff 09 00 08
        // Record length 0, record count ffff, no records
        00 1c 00 00 00 00 ff ff
    """, ErrorCode.WrongNumberReceivedBytes, "cannot be split into records of 0 bytes");

    // 258 round trips, each logged by CommunicationSequence
    [TestMethod, Timeout(10000)]
    public async Task Read_Szl_Last_Fragment_Never_Sent()
    {
        var cs = new CommunicationSequence {
            ConnectionOpenTemplates.ConnectionRequestConfirm,
            ConnectionOpenTemplates.CommunicationSetup,
            {
                SzlTemplates.ReadSzlRequest,
                """
                    // TPKT
                    03 00 00 29

                    // COTP
                    02 f0 80

                    // S7 SZL response
                    32 07 00 00 PDU1 PDU2 00 0c 00 0c
                    // Parameter, data unit reference 2c, more data units follow
                    00 01 12 08 12 84 01 01 2c 01 00 00
                    ff 09 00 08
                    // Record length 34, 1 record
                    00 1c 00 00 00 22 00 01
                """
            }
        };

        for (var i = 1; i < Plc.MaxSzlFragments; i++)
        {
            cs.Add(SzlTemplates.ContinuationRequest("01"), """
                // TPKT
                03 00 00 21

                // COTP
                02 f0 80

                // S7 SZL response
                32 07 00 00 PDU1 PDU2 00 0c 00 04
                // Parameter, data unit reference 2c, more data units follow
                00 01 12 08 12 84 01 01 2c 01 00 00
                // Data, no records
                ff 09 00 00
            """);
        }

        async Task Client(int port)
        {
            var conn = new Plc(IPAddress.Loopback.ToString(), port, new TsapPair(new Tsap(1, 2), new Tsap(3, 4)));
            await conn.OpenAsync();
            var exception = await Assert.ThrowsExceptionAsync<PlcException>(() => conn.ReadSzlAsync(0x001C, 0));
            Assert.AreEqual(ErrorCode.ReadData, exception.ErrorCode);
            StringAssert.Contains(exception.Message, $"within {Plc.MaxSzlFragments} fragments");
            conn.Close();
        }

        await Task.WhenAll(cs.Serve(out var port), Client(port));
    }

    private static Task AssertReadSzlThrowsPlcException(string response, ErrorCode errorCode, string message) =>
        SzlTemplates.AssertReadThrowsPlcException(conn => conn.ReadSzlAsync(0x001C, 0), response, errorCode, message);

    private static CommunicationSequence CreateTwoFragmentSequence(string recordCount = "00 03")
    {
        return new CommunicationSequence {
            ConnectionOpenTemplates.ConnectionRequestConfirm,
            ConnectionOpenTemplates.CommunicationSetup,
            {
                SzlTemplates.ReadSzlRequest,
                $$"""
                    // TPKT
                    03 00 00 55

                    // COTP
                    02 f0 80

                    // S7 SZL response
                    32 07 00 00 PDU1 PDU2 00 0c 00 38
                    // Parameter, sequence number 03, data unit reference 2c, more data units follow
                    00 01 12 08 12 84 01 03 2c 01 00 00
                    // Data, length 52
                    ff 09 00 34
                    // SZL-ID 0x001C, index 0x0000, record length 34, record count
                    00 1c 00 00 00 22 {{recordCount}}
                    // Record 0x0001
                    00 01
                    53 49 4d 41 54 49 43 20 33 30 30 28 31 29 00 00
                    00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00
                    // Record 0x0002, first 10 bytes
                    00 02
                    43 50 55 20 33 31 37 2d
                """
            },
            {
                SzlTemplates.ContinuationRequest("03"),
                """
                    // TPKT
                    03 00 00 5b

                    // COTP
                    02 f0 80

                    // S7 SZL response
                    32 07 00 00 PDU1 PDU2 00 0c 00 3e
                    // Parameter, sequence number 03, data unit reference 2c, last data unit
                    00 01 12 08 12 84 01 03 2c 00 00 00
                    // Data, length 58
                    ff 09 00 3a
                    // Record 0x0002, remaining 24 bytes
                    32 20 50 4e 2f 44 50 00
                    00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00
                    // Record 0x0007
                    00 07
                    43 50 55 20 33 31 37 2d 32 20 50 4e 2f 44 50 00
                    00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00
                """
            }
        };
    }

    /// <summary>
    /// The first fragment of <see cref="CreateTwoFragmentSequence"/>, after which the PLC closes the connection
    /// instead of answering the continuation request.
    /// </summary>
    private static CommunicationSequence CreateSequenceClosedAfterFirstFragment()
    {
        var cs = new CommunicationSequence();
        foreach (var pair in CreateTwoFragmentSequence().Take(3))
        {
            cs.Add(pair);
        }

        return cs;
    }

    /// <summary>
    /// Asserts that a failure below the S7 layer, such as a closed connection, is reported as
    /// <see cref="ErrorCode.ReadData"/> with the original exception as inner exception.
    /// </summary>
    private static void AssertTransportError(PlcException exception)
    {
        Assert.AreEqual(ErrorCode.ReadData, exception.ErrorCode);
        Assert.IsNotNull(exception.InnerException);
        Assert.IsNotInstanceOfType(exception.InnerException, typeof(PlcException));
    }

    private static void AssertRecords(byte[][] records)
    {
        Assert.AreEqual(3, records.Length);
        CollectionAssert.AreEqual(Record(0x0001, "SIMATIC 300(1)"), records[0]);
        CollectionAssert.AreEqual(Record(0x0002, "CPU 317-2 PN/DP"), records[1]);
        CollectionAssert.AreEqual(Record(0x0007, "CPU 317-2 PN/DP"), records[2]);
    }

    private static byte[] Record(ushort index, string text)
    {
        var record = new byte[34];
        record[0] = (byte)(index >> 8);
        record[1] = (byte)index;
        Encoding.ASCII.GetBytes(text, 0, text.Length, record, 2);

        return record;
    }
}
