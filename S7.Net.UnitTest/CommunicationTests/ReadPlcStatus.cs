using System.Net;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using S7.Net.Protocol;

namespace S7.Net.UnitTest.CommunicationTests;

[TestClass]
public class ReadPlcStatus
{
    private const string SzlReadRequest =
        """
            // TPKT
            03 00 00 21

            // COTP
            02 f0 80

            // S7 SZL read
            32 07 00 00 PDU1 PDU2 00 08 00 08 00 01 12 04 11 44
            01 00 ff 09 00 04 04 24 00 00
        """;

    private const string SzlReadErrorResponse =
        """
            // TPKT
            03 00 00 21

            // COTP
            02 f0 80

            // S7 SZL response with error code d4 01 (information function unavailable)
            // and return code 0a (object does not exist), without data
            32 07 00 00 PDU1 PDU2 00 0c 00 04 00 01 12 08 12 84
            01 02 00 00 d4 01 0a 00 00 00
        """;

    [TestMethod]
    public async Task Read_Status_Run()
    {
        var cs = new CommunicationSequence {
            ConnectionOpenTemplates.ConnectionRequestConfirm,
            ConnectionOpenTemplates.CommunicationSetup,
            {
                """
                    // TPKT
                    03 00 00 21

                    // COTP
                    02 f0 80

                    // S7 SZL read
                    32 07 00 00 PDU1 PDU2 00 08 00 08 00 01 12 04 11 44
                    01 00 ff 09 00 04 04 24 00 00
                """,
                """
                    // TPKT
                    03 00 00 3d

                    // COTP
                    02 f0 80

                    // S7 SZL response
                    32 07 00 00 PDU1 PDU2 00 0c 00 20 00 01 12 08 12 84
                    01 02 00 00 00 00 ff 09 00 1c 04 24 00 00 00 14
                    00 01 51 44 ff 08 00 00 00 00 00 00 00 00 14 08
                    20 12 05 28 34 94
                """
            }
        };

        async Task Client(int port)
        {
            var conn = new Plc(IPAddress.Loopback.ToString(), port, new TsapPair(new Tsap(1, 2), new Tsap(3, 4)));
            await conn.OpenAsync();
            var status = await conn.ReadStatusAsync();

            Assert.AreEqual(0x08, status);
            conn.Close();
        }

        await Task.WhenAll(cs.Serve(out var port), Client(port));
    }

    [TestMethod, Timeout(1000)]
    public async Task Read_Status_Run_Ignores_Previous_Mode()
    {
        var cs = new CommunicationSequence
        {
            ConnectionOpenTemplates.ConnectionRequestConfirm,
            ConnectionOpenTemplates.CommunicationSetup,
            {
                SzlReadRequest,
                """
                    // TPKT
                    03 00 00 3d

                    // COTP
                    02 f0 80

                    // S7 SZL response as in Read_Status_Run, but with mode transition 48:
                    // previous mode 4 (STOP), requested mode 8 (RUN)
                    32 07 00 00 PDU1 PDU2 00 0c 00 20 00 01 12 08 12 84
                    01 02 00 00 00 00 ff 09 00 1c 04 24 00 00 00 14
                    00 01 51 44 ff 48 00 00 00 00 00 00 00 00 14 08
                    20 12 05 28 34 94
                """
            }
        };

        async Task Client(int port)
        {
            var conn = new Plc(IPAddress.Loopback.ToString(), port, new TsapPair(new Tsap(1, 2), new Tsap(3, 4)));
            await conn.OpenAsync();
            var status = await conn.ReadStatusAsync();

            Assert.AreEqual(0x08, status);
            conn.Close();
        }

        await Task.WhenAll(cs.Serve(out var port), Client(port));
    }

    [TestMethod, Timeout(1000)]
    public async Task Read_Status_Ack_Header_Error()
    {
        var cs = new CommunicationSequence
        {
            ConnectionOpenTemplates.ConnectionRequestConfirm,
            ConnectionOpenTemplates.CommunicationSetup,
            {
                SzlReadRequest,
                """
                    // TPKT
                    03 00 00 13

                    // COTP
                    02 f0 80

                    // S7 ack without parameter and data, with error class 81 and error code 04
                    // (service not implemented or frame error)
                    32 02 00 00 PDU1 PDU2 00 00 00 00 81 04
                """
            }
        };

        async Task Client(int port)
        {
            var conn = new Plc(IPAddress.Loopback.ToString(), port, new TsapPair(new Tsap(1, 2), new Tsap(3, 4)));
            await conn.OpenAsync();
            var exception = await Assert.ThrowsExceptionAsync<PlcException>(() => conn.ReadStatusAsync());

            Assert.AreEqual(ErrorCode.ReadData, exception.ErrorCode);
            StringAssert.Contains(exception.Message, "error class 0x81 and error code 0x04");
            conn.Close();
        }

        await Task.WhenAll(cs.Serve(out var port), Client(port));
    }

    [TestMethod, Timeout(1000)]
    public async Task Read_Status_Ack_Data_Header_Error()
    {
        var cs = new CommunicationSequence
        {
            ConnectionOpenTemplates.ConnectionRequestConfirm,
            ConnectionOpenTemplates.CommunicationSetup,
            {
                SzlReadRequest,
                """
                    // TPKT
                    03 00 00 13

                    // COTP
                    02 f0 80

                    // S7 ack data without parameter and data, with error class 81 and error code 04
                    // (service not implemented or frame error)
                    32 03 00 00 PDU1 PDU2 00 00 00 00 81 04
                """
            }
        };

        async Task Client(int port)
        {
            var conn = new Plc(IPAddress.Loopback.ToString(), port, new TsapPair(new Tsap(1, 2), new Tsap(3, 4)));
            await conn.OpenAsync();
            var exception = await Assert.ThrowsExceptionAsync<PlcException>(() => conn.ReadStatusAsync());

            Assert.AreEqual(ErrorCode.ReadData, exception.ErrorCode);
            StringAssert.Contains(exception.Message, "error class 0x81 and error code 0x04");
            conn.Close();
        }

        await Task.WhenAll(cs.Serve(out var port), Client(port));
    }

    [TestMethod, Timeout(1000)]
    public async Task Read_Status_Unexpected_Message_Type()
    {
        var cs = new CommunicationSequence
        {
            ConnectionOpenTemplates.ConnectionRequestConfirm,
            ConnectionOpenTemplates.CommunicationSetup,
            {
                SzlReadRequest,
                """
                    // TPKT
                    03 00 00 3d

                    // COTP
                    02 f0 80

                    // S7 SZL response as in Read_Status_Run, but with message type 01 (job request)
                    // instead of 07 (user data)
                    32 01 00 00 PDU1 PDU2 00 0c 00 20 00 01 12 08 12 84
                    01 02 00 00 00 00 ff 09 00 1c 04 24 00 00 00 14
                    00 01 51 44 ff 08 00 00 00 00 00 00 00 00 14 08
                    20 12 05 28 34 94
                """
            }
        };

        async Task Client(int port)
        {
            var conn = new Plc(IPAddress.Loopback.ToString(), port, new TsapPair(new Tsap(1, 2), new Tsap(3, 4)));
            await conn.OpenAsync();
            var exception = await Assert.ThrowsExceptionAsync<PlcException>(() => conn.ReadStatusAsync());

            Assert.AreEqual(ErrorCode.ReadData, exception.ErrorCode);
            conn.Close();
        }

        await Task.WhenAll(cs.Serve(out var port), Client(port));
    }

    [TestMethod, Timeout(1000)]
    public async Task Read_Status_Pdu_Error_Code()
    {
        var cs = new CommunicationSequence
        {
            ConnectionOpenTemplates.ConnectionRequestConfirm,
            ConnectionOpenTemplates.CommunicationSetup,
            { SzlReadRequest, SzlReadErrorResponse }
        };

        async Task Client(int port)
        {
            var conn = new Plc(IPAddress.Loopback.ToString(), port, new TsapPair(new Tsap(1, 2), new Tsap(3, 4)));
            await conn.OpenAsync();
            var exception = await Assert.ThrowsExceptionAsync<PlcException>(() => conn.ReadStatusAsync());

            Assert.AreEqual(ErrorCode.ReadData, exception.ErrorCode);
            StringAssert.Contains(exception.Message, "0xD401");
            conn.Close();
        }

        await Task.WhenAll(cs.Serve(out var port), Client(port));
    }

    [TestMethod, Timeout(1000)]
    public async Task Read_Status_Pdu_Error_Code_Sync()
    {
        var cs = new CommunicationSequence
        {
            ConnectionOpenTemplates.ConnectionRequestConfirm,
            ConnectionOpenTemplates.CommunicationSetup,
            { SzlReadRequest, SzlReadErrorResponse }
        };

        void Client(int port)
        {
            var conn = new Plc(IPAddress.Loopback.ToString(), port, new TsapPair(new Tsap(1, 2), new Tsap(3, 4)));
            conn.Open();
            var exception = Assert.ThrowsException<PlcException>(() => conn.ReadStatus());

            Assert.AreEqual(ErrorCode.ReadData, exception.ErrorCode);
            StringAssert.Contains(exception.Message, "0xD401");
            conn.Close();
        }

        await Task.WhenAll(cs.Serve(out var port), Task.Run(() => Client(port)));
    }

    [TestMethod, Timeout(1000)]
    public async Task Read_Status_Error_Return_Code()
    {
        var cs = new CommunicationSequence
        {
            ConnectionOpenTemplates.ConnectionRequestConfirm,
            ConnectionOpenTemplates.CommunicationSetup,
            {
                SzlReadRequest,
                """
                    // TPKT
                    03 00 00 3d

                    // COTP
                    02 f0 80

                    // S7 SZL response as in Read_Status_Run, but with return code 0a (object does not exist)
                    32 07 00 00 PDU1 PDU2 00 0c 00 20 00 01 12 08 12 84
                    01 02 00 00 00 00 0a 09 00 1c 04 24 00 00 00 14
                    00 01 51 44 ff 08 00 00 00 00 00 00 00 00 14 08
                    20 12 05 28 34 94
                """
            }
        };

        async Task Client(int port)
        {
            var conn = new Plc(IPAddress.Loopback.ToString(), port, new TsapPair(new Tsap(1, 2), new Tsap(3, 4)));
            await conn.OpenAsync();
            var exception = await Assert.ThrowsExceptionAsync<PlcException>(() => conn.ReadStatusAsync());

            Assert.AreEqual(ErrorCode.ReadData, exception.ErrorCode);
            conn.Close();
        }

        await Task.WhenAll(cs.Serve(out var port), Client(port));
    }

    [TestMethod, Timeout(1000)]
    public async Task Read_Status_No_Data_Record()
    {
        var cs = new CommunicationSequence
        {
            ConnectionOpenTemplates.ConnectionRequestConfirm,
            ConnectionOpenTemplates.CommunicationSetup,
            {
                SzlReadRequest,
                """
                    // TPKT
                    03 00 00 29

                    // COTP
                    02 f0 80

                    // S7 SZL response with return code ff (success), but without data records:
                    // SZL-ID 0x0424, index 0, record length 20 bytes, record count 0
                    32 07 00 00 PDU1 PDU2 00 0c 00 0c 00 01 12 08 12 84
                    01 02 00 00 00 00 ff 09 00 08 04 24 00 00 00 14
                    00 00
                """
            }
        };

        async Task Client(int port)
        {
            var conn = new Plc(IPAddress.Loopback.ToString(), port, new TsapPair(new Tsap(1, 2), new Tsap(3, 4)));
            await conn.OpenAsync();
            var exception = await Assert.ThrowsExceptionAsync<PlcException>(() => conn.ReadStatusAsync());

            Assert.AreEqual(ErrorCode.WrongNumberReceivedBytes, exception.ErrorCode);
            conn.Close();
        }

        await Task.WhenAll(cs.Serve(out var port), Client(port));
    }
}