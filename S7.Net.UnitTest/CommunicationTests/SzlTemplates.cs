using System;
using System.Net;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using S7.Net.Protocol;

namespace S7.Net.UnitTest.CommunicationTests;

internal static class SzlTemplates
{
    /// <summary>
    /// The request to read SZL-ID 0x001C, index 0x0000.
    /// </summary>
    public const string ReadSzlRequest = """
        // TPKT
        03 00 00 21

        // COTP
        02 f0 80

        // S7 SZL read, SZL-ID 0x001C, index 0x0000
        32 07 00 00 PDU1 PDU2 00 08 00 08 00 01 12 04 11 44
        01 00 ff 09 00 04 00 1c 00 00
    """;

    /// <summary>
    /// The request for the next fragment of an SZL response.
    /// </summary>
    /// <param name="sequenceNumber">The sequence number of the previous response, as a hex byte.</param>
    public static string ContinuationRequest(string sequenceNumber) => $$"""
        // TPKT
        03 00 00 21

        // COTP
        02 f0 80

        // S7 SZL read continuation
        32 07 00 00 PDU1 PDU2 00 0c 00 04
        // Parameter: syntax ID 12 (extended parameter), type request, sequence number of the previous
        // response, data unit reference, last data unit and error code 0
        00 01 12 08 12 44 01 {{sequenceNumber}} 00 00 00 00
        // Data
        0a 00 00 00
    """;

    /// <summary>
    /// Answers <see cref="ReadSzlRequest"/> with <paramref name="response"/> and asserts that
    /// <paramref name="read"/> throws a <see cref="PlcException"/>.
    /// </summary>
    public static async Task AssertReadThrowsPlcException(Func<Plc, Task> read, string response, ErrorCode errorCode,
        string message)
    {
        var cs = new CommunicationSequence {
            ConnectionOpenTemplates.ConnectionRequestConfirm,
            ConnectionOpenTemplates.CommunicationSetup,
            { ReadSzlRequest, response }
        };

        async Task Client(int port)
        {
            var conn = new Plc(IPAddress.Loopback.ToString(), port, new TsapPair(new Tsap(1, 2), new Tsap(3, 4)));
            await conn.OpenAsync();
            var exception = await Assert.ThrowsExceptionAsync<PlcException>(() => read(conn));
            Assert.AreEqual(errorCode, exception.ErrorCode);
            StringAssert.Contains(exception.Message, message);
            conn.Close();
        }

        await Task.WhenAll(cs.Serve(out var port), Client(port));
    }
}
