using System.Collections.Generic;
using System.Net;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using S7.Net.Protocol;
using S7.Net.Types;

namespace S7.Net.UnitTest.CommunicationTests;

/// <summary>
/// Verifies the 24 bit address (byte address * 8 + bit number) that is sent in read and write requests.
/// </summary>
[TestClass]
public class AddressEncoding
{
    [DataTestMethod, Timeout(1000)]
    [DataRow(65535, "07 ff f8")]
    [DataRow(73727, "08 ff f8")]
    public async Task Read_Bytes(int startByteAdr, string address)
    {
        var cs = new CommunicationSequence
        {
            ConnectionOpenTemplates.ConnectionRequestConfirm,
            ConnectionOpenTemplates.CommunicationSetup,
            ReadSingleByte("00 01", address)
        };

        async Task Client(int port)
        {
            var conn = new Plc(IPAddress.Loopback.ToString(), port, new TsapPair(new Tsap(1, 2), new Tsap(3, 4)));
            await conn.OpenAsync();
            var bytes = await conn.ReadBytesAsync(DataType.DataBlock, 1, startByteAdr, 1);

            CollectionAssert.AreEqual(new byte[] { 0x2a }, bytes);
            conn.Close();
        }

        await Task.WhenAll(cs.Serve(out var port), Client(port));
    }

    [TestMethod, Timeout(1000)]
    public async Task Read_Bytes_Sync()
    {
        var cs = new CommunicationSequence
        {
            ConnectionOpenTemplates.ConnectionRequestConfirm,
            ConnectionOpenTemplates.CommunicationSetup,
            ReadSingleByte("00 01", "07 ff f8")
        };

        void Client(int port)
        {
            var conn = new Plc(IPAddress.Loopback.ToString(), port, new TsapPair(new Tsap(1, 2), new Tsap(3, 4)));
            conn.Open();
            var bytes = conn.ReadBytes(DataType.DataBlock, 1, 65535, 1);

            CollectionAssert.AreEqual(new byte[] { 0x2a }, bytes);
            conn.Close();
        }

        await Task.WhenAll(cs.Serve(out var port), Task.Run(() => Client(port)));
    }

    [TestMethod, Timeout(1000)]
    public async Task Read_Multiple_Vars()
    {
        var cs = new CommunicationSequence
        {
            ConnectionOpenTemplates.ConnectionRequestConfirm,
            ConnectionOpenTemplates.CommunicationSetup,
            ReadSingleByte("00 01", "07 ff f8")
        };

        async Task Client(int port)
        {
            var conn = new Plc(IPAddress.Loopback.ToString(), port, new TsapPair(new Tsap(1, 2), new Tsap(3, 4)));
            await conn.OpenAsync();
            var dataItem = new DataItem { DataType = DataType.DataBlock, DB = 1, StartByteAdr = 65535, VarType = VarType.Byte, Count = 1 };
            await conn.ReadMultipleVarsAsync(new List<DataItem> { dataItem });

            Assert.AreEqual((byte)0x2a, dataItem.Value);
            conn.Close();
        }

        await Task.WhenAll(cs.Serve(out var port), Client(port));
    }

    [TestMethod, Timeout(1000)]
    public async Task Read_Multiple_Vars_Sync()
    {
        var cs = new CommunicationSequence
        {
            ConnectionOpenTemplates.ConnectionRequestConfirm,
            ConnectionOpenTemplates.CommunicationSetup,
            ReadSingleByte("00 01", "07 ff f8")
        };

        void Client(int port)
        {
            var conn = new Plc(IPAddress.Loopback.ToString(), port, new TsapPair(new Tsap(1, 2), new Tsap(3, 4)));
            conn.Open();
            var dataItem = new DataItem { DataType = DataType.DataBlock, DB = 1, StartByteAdr = 65535, VarType = VarType.Byte, Count = 1 };
            conn.ReadMultipleVars(new List<DataItem> { dataItem });

            Assert.AreEqual((byte)0x2a, dataItem.Value);
            conn.Close();
        }

        await Task.WhenAll(cs.Serve(out var port), Task.Run(() => Client(port)));
    }

    [TestMethod, Timeout(1000)]
    public async Task Read_Timer()
    {
        var cs = new CommunicationSequence
        {
            ConnectionOpenTemplates.ConnectionRequestConfirm,
            ConnectionOpenTemplates.CommunicationSetup,
            {
                """
                    // TPKT
                    03 00 00 1f

                    // COTP
                    02 f0 80

                    // S7 read var, 1 item
                    32 01 00 00 PDU1 PDU2 00 0e 00 00 04 01

                    // Item: transport size TIMER, count 2, DB 0, area timer,
                    // address is the timer number (8192), not multiplied by 8
                    12 0a 10 1d 00 02 00 00 1d 00 20 00
                """,
                """
                    // TPKT
                    03 00 00 1b

                    // COTP
                    02 f0 80

                    // S7 read var response, 1 item
                    32 03 00 00 PDU1 PDU2 00 02 00 06 00 00 04 01

                    // Item: success, OCTET STRING, 2 bytes
                    ff 09 00 02 12 34
                """
            }
        };

        async Task Client(int port)
        {
            var conn = new Plc(IPAddress.Loopback.ToString(), port, new TsapPair(new Tsap(1, 2), new Tsap(3, 4)));
            await conn.OpenAsync();
            var bytes = await conn.ReadBytesAsync(DataType.Timer, 0, 8192, 2);

            CollectionAssert.AreEqual(new byte[] { 0x12, 0x34 }, bytes);
            conn.Close();
        }

        await Task.WhenAll(cs.Serve(out var port), Client(port));
    }

    [TestMethod, Timeout(1000)]
    public async Task Write_Bytes()
    {
        var cs = new CommunicationSequence
        {
            ConnectionOpenTemplates.ConnectionRequestConfirm,
            ConnectionOpenTemplates.CommunicationSetup,
            WriteSingleByte("07 ff f8")
        };

        async Task Client(int port)
        {
            var conn = new Plc(IPAddress.Loopback.ToString(), port, new TsapPair(new Tsap(1, 2), new Tsap(3, 4)));
            await conn.OpenAsync();
            await conn.WriteBytesAsync(DataType.DataBlock, 1, 65535, new byte[] { 0x2a });
            conn.Close();
        }

        await Task.WhenAll(cs.Serve(out var port), Client(port));
    }

    [TestMethod, Timeout(1000)]
    public async Task Write_Bytes_Sync()
    {
        var cs = new CommunicationSequence
        {
            ConnectionOpenTemplates.ConnectionRequestConfirm,
            ConnectionOpenTemplates.CommunicationSetup,
            WriteSingleByte("07 ff f8")
        };

        void Client(int port)
        {
            var conn = new Plc(IPAddress.Loopback.ToString(), port, new TsapPair(new Tsap(1, 2), new Tsap(3, 4)));
            conn.Open();
            conn.WriteBytes(DataType.DataBlock, 1, 65535, new byte[] { 0x2a });
            conn.Close();
        }

        await Task.WhenAll(cs.Serve(out var port), Task.Run(() => Client(port)));
    }

    [TestMethod, Timeout(1000)]
    public async Task Write_Bit()
    {
        var cs = new CommunicationSequence
        {
            ConnectionOpenTemplates.ConnectionRequestConfirm,
            ConnectionOpenTemplates.CommunicationSetup,
            WriteSingleBit("07 ff ff")
        };

        async Task Client(int port)
        {
            var conn = new Plc(IPAddress.Loopback.ToString(), port, new TsapPair(new Tsap(1, 2), new Tsap(3, 4)));
            await conn.OpenAsync();
            await conn.WriteBitAsync(DataType.DataBlock, 1, 65535, 7, true);
            conn.Close();
        }

        await Task.WhenAll(cs.Serve(out var port), Client(port));
    }

    [TestMethod, Timeout(1000)]
    public async Task Write_Bit_Sync()
    {
        var cs = new CommunicationSequence
        {
            ConnectionOpenTemplates.ConnectionRequestConfirm,
            ConnectionOpenTemplates.CommunicationSetup,
            WriteSingleBit("07 ff ff")
        };

        void Client(int port)
        {
            var conn = new Plc(IPAddress.Loopback.ToString(), port, new TsapPair(new Tsap(1, 2), new Tsap(3, 4)));
            conn.Open();
            conn.WriteBit(DataType.DataBlock, 1, 65535, 7, true);
            conn.Close();
        }

        await Task.WhenAll(cs.Serve(out var port), Task.Run(() => Client(port)));
    }

    [TestMethod, Timeout(1000)]
    public async Task Read_Bytes_Highest_Db_And_Address()
    {
        var cs = new CommunicationSequence
        {
            ConnectionOpenTemplates.ConnectionRequestConfirm,
            ConnectionOpenTemplates.CommunicationSetup,
            ReadSingleByte("ff ff", "ff ff f8")
        };

        async Task Client(int port)
        {
            var conn = new Plc(IPAddress.Loopback.ToString(), port, new TsapPair(new Tsap(1, 2), new Tsap(3, 4)));
            await conn.OpenAsync();
            var bytes = await conn.ReadBytesAsync(DataType.DataBlock, 65535, 0x1FFFFF, 1);

            CollectionAssert.AreEqual(new byte[] { 0x2a }, bytes);
            conn.Close();
        }

        await Task.WhenAll(cs.Serve(out var port), Client(port));
    }

    [TestMethod, Timeout(1000)]
    public async Task Write_Data_Item_Highest_Db_And_Address()
    {
        var cs = new CommunicationSequence
        {
            ConnectionOpenTemplates.ConnectionRequestConfirm,
            ConnectionOpenTemplates.CommunicationSetup,
            {
                """
                    // TPKT
                    03 00 00 25

                    // COTP
                    02 f0 80

                    // S7 write var, 1 item
                    32 01 00 00 PDU1 PDU2 00 0e 00 06 05 01

                    // Item: transport size BYTE, count 2, DB 65535, area DB, address 2097150.0
                    12 0a 10 02 00 02 ff ff 84 ff ff f0

                    // Data: transport size BYTE, 16 bits, value
                    00 04 00 10 12 34
                """,
                WriteResponse
            }
        };

        async Task Client(int port)
        {
            var conn = new Plc(IPAddress.Loopback.ToString(), port, new TsapPair(new Tsap(1, 2), new Tsap(3, 4)));
            await conn.OpenAsync();
            // Count 0 of VarType.Word is 0 bytes, but the request writes the 2 bytes of the value.
            var dataItem = new DataItem { DataType = DataType.DataBlock, DB = 65535, StartByteAdr = 0x1FFFFE, VarType = VarType.Word, Count = 0, Value = (ushort)0x1234 };
            await conn.WriteAsync(dataItem);
            conn.Close();
        }

        await Task.WhenAll(cs.Serve(out var port), Client(port));
    }

    /// <summary>
    /// Request and response for reading a single byte (value 0x2a) from a DB.
    /// </summary>
    /// <param name="db">The DB number as two hex bytes.</param>
    /// <param name="address">The address as three hex bytes.</param>
    private static RequestResponsePair ReadSingleByte(string db, string address) => new(
        $"""
            // TPKT
            03 00 00 1f

            // COTP
            02 f0 80

            // S7 read var, 1 item
            32 01 00 00 PDU1 PDU2 00 0e 00 00 04 01

            // Item: transport size BYTE, count 1, DB number, area DB, address
            12 0a 10 02 00 01 {db} 84 {address}
        """,
        """
            // TPKT
            03 00 00 1a

            // COTP
            02 f0 80

            // S7 read var response, 1 item
            32 03 00 00 PDU1 PDU2 00 02 00 05 00 00 04 01

            // Item: success, transport size BYTE, 8 bits, value
            ff 04 00 08 2a
        """);

    /// <summary>
    /// Request and response for writing a single byte (value 0x2a) to DB1.
    /// </summary>
    /// <param name="address">The address as three hex bytes.</param>
    private static RequestResponsePair WriteSingleByte(string address) => new(
        $"""
            // TPKT
            03 00 00 24

            // COTP
            02 f0 80

            // S7 write var, 1 item
            32 01 00 00 PDU1 PDU2 00 0e 00 05 05 01

            // Item: transport size BYTE, count 1, DB 1, area DB, address
            12 0a 10 02 00 01 00 01 84 {address}

            // Data: transport size BYTE, 8 bits, value
            00 04 00 08 2a
        """,
        WriteResponse);

    /// <summary>
    /// Request and response for writing a single bit (value 1) to DB1.
    /// </summary>
    /// <param name="address">The address (byte address * 8 + bit number) as three hex bytes.</param>
    private static RequestResponsePair WriteSingleBit(string address) => new(
        $"""
            // TPKT
            03 00 00 24

            // COTP
            02 f0 80

            // S7 write var, 1 item
            32 01 00 00 PDU1 PDU2 00 0e 00 05 05 01

            // Item: transport size BIT, count 1, DB 1, area DB, address
            12 0a 10 01 00 01 00 01 84 {address}

            // Data: transport size BIT, 1 bit, value
            00 03 00 01 01
        """,
        WriteResponse);

    private const string WriteResponse = """
        // TPKT
        03 00 00 16

        // COTP
        02 f0 80

        // S7 write var response, 1 item
        32 03 00 00 PDU1 PDU2 00 02 00 01 00 00 05 01

        // Item: success
        ff
        """;
}
