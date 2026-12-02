using System;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using S7.Net.Protocol;

namespace S7.Net.UnitTest.CommunicationTests;

[TestClass]
public class WriteBytesChunkSize
{
    /// <summary>
    /// The PDU size of 960 negotiated by <see cref="ConnectionOpenTemplates.CommunicationSetup"/> minus the
    /// 28 bytes of S7 header (10), parameter (14) and data item header (4) of a write request.
    /// </summary>
    private const int MaxChunkSize = 960 - 28;

    [TestMethod, Timeout(1000)]
    public async Task WriteBytesAsync_Max_Chunk_Size_In_One_Request()
    {
        await AssertWriteRequests(WriteBytesAsync, MaxChunkSize, MaxChunkSize);
    }

    [TestMethod, Timeout(1000)]
    public async Task WriteBytesAsync_Max_Chunk_Size_Plus_One_In_Two_Requests()
    {
        await AssertWriteRequests(WriteBytesAsync, MaxChunkSize + 1, MaxChunkSize, 1);
    }

    [TestMethod, Timeout(1000)]
    public async Task WriteBytes_Max_Chunk_Size_In_One_Request()
    {
        await AssertWriteRequests(WriteBytes, MaxChunkSize, MaxChunkSize);
    }

    [TestMethod, Timeout(1000)]
    public async Task WriteBytes_Max_Chunk_Size_Plus_One_In_Two_Requests()
    {
        await AssertWriteRequests(WriteBytes, MaxChunkSize + 1, MaxChunkSize, 1);
    }

    private static Task WriteBytesAsync(Plc plc, byte[] data) =>
        plc.WriteBytesAsync(DataType.DataBlock, 1, 0, data);

    private static Task WriteBytes(Plc plc, byte[] data) =>
        Task.Run(() => plc.WriteBytes(DataType.DataBlock, 1, 0, data));

    /// <summary>
    /// Writes <paramref name="length"/> bytes to DB1.DBB0 and expects write requests with
    /// <paramref name="requestSizes"/> bytes of data each.
    /// </summary>
    private static async Task AssertWriteRequests(Func<Plc, byte[], Task> write, int length, params int[] requestSizes)
    {
        var data = Enumerable.Range(0, length).Select(i => (byte)i).ToArray();

        var cs = new CommunicationSequence
        {
            ConnectionOpenTemplates.ConnectionRequestConfirm,
            ConnectionOpenTemplates.CommunicationSetup
        };

        var startByte = 0;
        foreach (var size in requestSizes)
        {
            cs.Add(WriteRequest(startByte, data.Skip(startByte).Take(size).ToArray()), WriteResponse);
            startByte += size;
        }

        async Task Client(int port)
        {
            var conn = new Plc(IPAddress.Loopback.ToString(), port, new TsapPair(new Tsap(1, 2), new Tsap(3, 4)));
            await conn.OpenAsync();
            await write(conn, data);
            conn.Close();
        }

        await Task.WhenAll(cs.Serve(out var port), Client(port));
    }

    private static string WriteRequest(int startByte, byte[] data) =>
        $"""
            // TPKT
            03 00 {Word(35 + data.Length)}

            // COTP
            02 f0 80

            // S7 header: job, parameter length 14, data length
            32 01 00 00 PDU1 PDU2 00 0e {Word(4 + data.Length)}

            // Parameter: write var, 1 item, item spec (bytes), byte count, DB 1, area DB, bit address
            05 01 12 0a 10 02 {Word(data.Length)} 00 01 84 {(startByte * 8) >> 16:x2} {Word(startByte * 8)}

            // Data item: reserved, transport size, length in bits, data
            00 04 {Word(data.Length * 8)}
            {string.Join(" ", data.Select(b => b.ToString("x2")))}
        """;

    private const string WriteResponse =
        """
            // TPKT
            03 00 00 16

            // COTP
            02 f0 80

            // S7 header: ack data, parameter length 2, data length 1, no error
            32 03 00 00 PDU1 PDU2 00 02 00 01 00 00

            // Parameter: write var, 1 item
            05 01

            // Data: return code success
            ff
        """;

    private static string Word(int value) => $"{(value >> 8) & 0xff:x2} {value & 0xff:x2}";
}
