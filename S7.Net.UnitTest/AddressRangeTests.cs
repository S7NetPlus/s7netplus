using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using S7.Net.Types;

namespace S7.Net.UnitTest;

/// <summary>
/// Invalid DB numbers, addresses and byte counts must be rejected before any I/O,
/// therefore these tests use a <see cref="Plc"/> that was never opened.
/// </summary>
[TestClass]
public class AddressRangeTests
{
    private readonly Plc plc = new Plc(CpuType.S7300, "127.0.0.1", 0, 2);

    [DataTestMethod]
    [DataRow(65536, 0, 1, "db")]
    [DataRow(-1, 0, 1, "db")]
    [DataRow(1, -1, 1, "startByteAdr")]
    [DataRow(1, 0x1FFFFF, 2, "startByteAdr")]
    // Takes several requests, only the last one would be out of range
    [DataRow(1, 0x200000 - 1000, 1001, "startByteAdr")]
    [DataRow(1, 0, -1, "count")]
    public async Task Read_Bytes(int db, int startByteAdr, int count, string paramName)
    {
        var ex = Assert.ThrowsException<ArgumentOutOfRangeException>(
            () => plc.ReadBytes(DataType.DataBlock, db, startByteAdr, count));
        Assert.AreEqual(paramName, ex.ParamName);

        ex = await Assert.ThrowsExceptionAsync<ArgumentOutOfRangeException>(
            () => plc.ReadBytesAsync(DataType.DataBlock, db, startByteAdr, count));
        Assert.AreEqual(paramName, ex.ParamName);
    }

    [DataTestMethod]
    [DataRow(65536, 0, 1, "db")]
    [DataRow(1, -1, 1, "startByteAdr")]
    // Takes several requests, only the last one would be out of range
    [DataRow(1, 0x200000 - 1000, 1001, "startByteAdr")]
    public async Task Read_Bytes_Into_Buffer(int db, int startByteAdr, int count, string paramName)
    {
        var buffer = new byte[count];

        var ex = Assert.ThrowsException<ArgumentOutOfRangeException>(
            () => plc.ReadBytes(buffer, DataType.DataBlock, db, startByteAdr));
        Assert.AreEqual(paramName, ex.ParamName);

        ex = await Assert.ThrowsExceptionAsync<ArgumentOutOfRangeException>(
            () => plc.ReadBytesAsync(buffer, DataType.DataBlock, db, startByteAdr));
        Assert.AreEqual(paramName, ex.ParamName);
    }

    [DataTestMethod]
    [DataRow(65536, 0, 1, "db")]
    [DataRow(-1, 0, 1, "db")]
    [DataRow(1, -1, 1, "startByteAdr")]
    [DataRow(1, 0x1FFFFF, 2, "startByteAdr")]
    // Takes several requests, only the last one would be out of range
    [DataRow(1, 0x200000 - 1000, 1001, "startByteAdr")]
    public async Task Write_Bytes(int db, int startByteAdr, int count, string paramName)
    {
        var value = new byte[count];

        var ex = Assert.ThrowsException<ArgumentOutOfRangeException>(
            () => plc.WriteBytes(DataType.DataBlock, db, startByteAdr, value));
        Assert.AreEqual(paramName, ex.ParamName);

        ex = await Assert.ThrowsExceptionAsync<ArgumentOutOfRangeException>(
            () => plc.WriteBytesAsync(DataType.DataBlock, db, startByteAdr, value));
        Assert.AreEqual(paramName, ex.ParamName);
    }

    [DataTestMethod]
    [DataRow(65536, 0, "db")]
    [DataRow(-1, 0, "db")]
    [DataRow(1, -1, "startByteAdr")]
    [DataRow(1, 0x200000, "startByteAdr")]
    public async Task Write_Bit(int db, int startByteAdr, string paramName)
    {
        var ex = Assert.ThrowsException<ArgumentOutOfRangeException>(
            () => plc.WriteBit(DataType.DataBlock, db, startByteAdr, 0, true));
        Assert.AreEqual(paramName, ex.ParamName);

        ex = await Assert.ThrowsExceptionAsync<ArgumentOutOfRangeException>(
            () => plc.WriteBitAsync(DataType.DataBlock, db, startByteAdr, 0, true));
        Assert.AreEqual(paramName, ex.ParamName);
    }

    [DataTestMethod]
    [DataRow(65536, 0, VarType.Byte, 1)]
    [DataRow(-1, 0, VarType.Byte, 1)]
    [DataRow(1, -1, VarType.Byte, 1)]
    [DataRow(1, 0x1FFFFF, VarType.Byte, 2)]
    [DataRow(1, 0, VarType.Word, -1)]
    public async Task Read_Multiple_Vars(int db, int startByteAdr, VarType varType, int count)
    {
        // Only the second item is invalid.
        var dataItems = new List<DataItem>
        {
            new DataItem { DataType = DataType.DataBlock, DB = 1, StartByteAdr = 0, VarType = VarType.Byte, Count = 1 },
            new DataItem { DataType = DataType.DataBlock, DB = db, StartByteAdr = startByteAdr, VarType = varType, Count = count }
        };

        var ex = Assert.ThrowsException<ArgumentOutOfRangeException>(() => plc.ReadMultipleVars(dataItems));
        Assert.AreEqual("dataItems", ex.ParamName);

        ex = await Assert.ThrowsExceptionAsync<ArgumentOutOfRangeException>(() => plc.ReadMultipleVarsAsync(dataItems));
        Assert.AreEqual("dataItems", ex.ParamName);
    }

    [DataTestMethod]
    [DataRow(65536, 0, VarType.Byte, 1, 1)]
    [DataRow(-1, 0, VarType.Byte, 1, 1)]
    [DataRow(1, -1, VarType.Byte, 1, 1)]
    [DataRow(1, 0x1FFFFF, VarType.Byte, 2, 2)]
    // The request writes the value, not Count elements of VarType
    [DataRow(1, 0x1FFFFF, VarType.Byte, 1, 10)]
    public async Task Write_Data_Items(int db, int startByteAdr, VarType varType, int count, int valueLength)
    {
        // Only the second item is invalid.
        var dataItems = new[]
        {
            new DataItem { DataType = DataType.DataBlock, DB = 1, StartByteAdr = 0, VarType = VarType.Byte, Count = 1, Value = (byte)0 },
            new DataItem { DataType = DataType.DataBlock, DB = db, StartByteAdr = startByteAdr, VarType = varType, Count = count, Value = new byte[valueLength] }
        };

        var ex = Assert.ThrowsException<ArgumentOutOfRangeException>(() => plc.Write(dataItems));
        Assert.AreEqual("dataItems", ex.ParamName);

        ex = await Assert.ThrowsExceptionAsync<ArgumentOutOfRangeException>(() => plc.WriteAsync(dataItems));
        Assert.AreEqual("dataItems", ex.ParamName);
    }

    [TestMethod]
    public async Task Zero_Bytes_Are_Accepted_Without_IO()
    {
        // As before, accessing zero bytes sends no request, so it also works without a connection.
        CollectionAssert.AreEqual(Array.Empty<byte>(), plc.ReadBytes(DataType.DataBlock, 1, 0, 0));
        CollectionAssert.AreEqual(Array.Empty<byte>(), await plc.ReadBytesAsync(DataType.DataBlock, 1, 0, 0));
        plc.ReadBytes(Array.Empty<byte>(), DataType.DataBlock, 1, 0);
        await plc.ReadBytesAsync(Array.Empty<byte>(), DataType.DataBlock, 1, 0);
        plc.WriteBytes(DataType.DataBlock, 1, 0, Array.Empty<byte>());
        await plc.WriteBytesAsync(DataType.DataBlock, 1, 0, Array.Empty<byte>());
        Assert.IsNull(plc.Read(DataType.DataBlock, 1, 0, VarType.Word, 0));
        Assert.IsNull(await plc.ReadAsync(DataType.DataBlock, 1, 0, VarType.Word, 0));
    }
}
