using System.Net;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using S7.Net.Protocol;

namespace S7.Net.UnitTest.CommunicationTests;

[TestClass]
public class ReadCpuInfo
{
    [TestMethod, Timeout(1000)]
    public async Task Read_Cpu_Info_Single_Fragment()
    {
        // The ten records of a CPU modelled on an S7-300, in a single response
        var cs = new CommunicationSequence {
            ConnectionOpenTemplates.ConnectionRequestConfirm,
            ConnectionOpenTemplates.CommunicationSetup,
            {
                SzlTemplates.ReadSzlRequest,
                """
                    // TPKT
                    03 00 01 7d

                    // COTP
                    02 f0 80

                    // S7 SZL response
                    32 07 00 00 PDU1 PDU2 00 0c 01 60
                    // Parameter, last data unit
                    00 01 12 08 12 84 01 01 00 00 00 00
                    // Data, length 348
                    ff 09 01 5c
                    // SZL-ID 0x001C, index 0x0000, record length 34, 10 records
                    00 1c 00 00 00 22 00 0a
                    // Record 0x0001: name of the automation system
                    00 01
                    53 49 4d 41 54 49 43 20 33 30 30 28 31 29 00 00
                    00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00
                    // Record 0x0002: name of the module
                    00 02
                    43 50 55 20 33 31 37 2d 32 20 50 4e 2f 44 50 00
                    00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00
                    // Record 0x0003: plant designation, padded with spaces and NUL
                    00 03
                    4c 69 6e 65 20 34 20 20 20 20 20 20 20 20 20 20
                    00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00
                    // Record 0x0004: copyright
                    00 04
                    43 6f 70 79 72 69 67 68 74 20 28 43 29 20 45 78
                    61 6d 70 6c 65 20 4c 74 64 2e 00 00 00 00 00 00
                    // Record 0x0005: serial number of the module
                    00 05
                    53 20 43 2d 58 34 55 34 32 31 33 30 32 30 30 39
                    00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00
                    // Record 0x0007: module type name
                    00 07
                    43 50 55 20 33 31 37 2d 32 20 50 4e 2f 44 50 00
                    00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00
                    // Record 0x0008: serial number of the memory card
                    00 08
                    4d 4d 43 20 35 44 30 41 34 31 43 38 00 00 00 00
                    00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00
                    // Record 0x0009: manufacturer and profile IDs, binary
                    00 09
                    12 34 56 78 9a bc 00 00 00 00 00 00 00 00 00 00
                    00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00
                    // Record 0x000a: OEM copyright string and IDs, empty
                    00 0a
                    00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00
                    00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00
                    // Record 0x000b: location designation, empty
                    00 0b
                    00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00
                    00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00
                """
            }
        };

        async Task Client(int port)
        {
            var conn = new Plc(IPAddress.Loopback.ToString(), port, new TsapPair(new Tsap(1, 2), new Tsap(3, 4)));
            await conn.OpenAsync();
            var cpuInfo = await conn.ReadCpuInfoAsync();

            AssertS7300CpuInfo(cpuInfo);
            conn.Close();
        }

        await Task.WhenAll(cs.Serve(out var port), Client(port));
    }

    [TestMethod, Timeout(1000)]
    public async Task Read_Cpu_Info_Two_Fragments_Sync()
    {
        // The same records in two fragments of 214 and 134 bytes of data, modelled on an S7-300 with a PDU size
        // of 240 bytes. The scripted setup negotiates 960 bytes, the client does not check the fragment size.
        var cs = new CommunicationSequence {
            ConnectionOpenTemplates.ConnectionRequestConfirm,
            ConnectionOpenTemplates.CommunicationSetup,
            {
                SzlTemplates.ReadSzlRequest,
                """
                    // TPKT
                    03 00 00 f7

                    // COTP
                    02 f0 80

                    // S7 SZL response
                    32 07 00 00 PDU1 PDU2 00 0c 00 da
                    // Parameter, sequence number 01, data unit reference 2c, more data units follow
                    00 01 12 08 12 84 01 01 2c 01 00 00
                    // Data, length 214
                    ff 09 00 d6
                    // SZL-ID 0x001C, index 0x0000, record length 34, 10 records
                    00 1c 00 00 00 22 00 0a
                    // Record 0x0001
                    00 01
                    53 49 4d 41 54 49 43 20 33 30 30 28 31 29 00 00
                    00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00
                    // Record 0x0002
                    00 02
                    43 50 55 20 33 31 37 2d 32 20 50 4e 2f 44 50 00
                    00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00
                    // Record 0x0003
                    00 03
                    4c 69 6e 65 20 34 20 20 20 20 20 20 20 20 20 20
                    00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00
                    // Record 0x0004
                    00 04
                    43 6f 70 79 72 69 67 68 74 20 28 43 29 20 45 78
                    61 6d 70 6c 65 20 4c 74 64 2e 00 00 00 00 00 00
                    // Record 0x0005
                    00 05
                    53 20 43 2d 58 34 55 34 32 31 33 30 32 30 30 39
                    00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00
                    // Record 0x0007
                    00 07
                    43 50 55 20 33 31 37 2d 32 20 50 4e 2f 44 50 00
                    00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00
                    // Record 0x0008, index only
                    00 08
                """
            },
            {
                SzlTemplates.ContinuationRequest("01"),
                """
                    // TPKT
                    03 00 00 a7

                    // COTP
                    02 f0 80

                    // S7 SZL response
                    32 07 00 00 PDU1 PDU2 00 0c 00 8a
                    // Parameter, sequence number 01, data unit reference 2c, last data unit
                    00 01 12 08 12 84 01 01 2c 00 00 00
                    // Data, length 134
                    ff 09 00 86
                    // Record 0x0008, remaining 32 bytes
                    4d 4d 43 20 35 44 30 41 34 31 43 38 00 00 00 00
                    00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00
                    // Record 0x0009
                    00 09
                    12 34 56 78 9a bc 00 00 00 00 00 00 00 00 00 00
                    00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00
                    // Record 0x000a
                    00 0a
                    00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00
                    00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00
                    // Record 0x000b
                    00 0b
                    00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00
                    00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00
                """
            }
        };

        void Client(int port)
        {
            var conn = new Plc(IPAddress.Loopback.ToString(), port, new TsapPair(new Tsap(1, 2), new Tsap(3, 4)));
            conn.Open();
            var cpuInfo = conn.ReadCpuInfo();

            AssertS7300CpuInfo(cpuInfo);
            conn.Close();
        }

        await Task.WhenAll(cs.Serve(out var port), Task.Run(() => Client(port)));
    }

    [TestMethod, Timeout(1000)]
    public async Task Read_Cpu_Info_Missing_And_Reordered_Records()
    {
        // Only some of the records, in a different order. Record 0x0009 is binary and not decoded.
        var cs = new CommunicationSequence {
            ConnectionOpenTemplates.ConnectionRequestConfirm,
            ConnectionOpenTemplates.CommunicationSetup,
            {
                SzlTemplates.ReadSzlRequest,
                """
                    // TPKT
                    03 00 00 b1

                    // COTP
                    02 f0 80

                    // S7 SZL response
                    32 07 00 00 PDU1 PDU2 00 0c 00 94
                    // Parameter, last data unit
                    00 01 12 08 12 84 01 01 00 00 00 00
                    // Data, length 144
                    ff 09 00 90
                    // SZL-ID 0x001C, index 0x0000, record length 34, 4 records
                    00 1c 00 00 00 22 00 04
                    // Record 0x0007: module type name
                    00 07
                    43 50 55 20 31 35 31 36 2d 33 20 50 4e 2f 44 50
                    00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00
                    // Record 0x0009: manufacturer and profile IDs, binary
                    00 09
                    12 34 56 78 9a bc 00 00 00 00 00 00 00 00 00 00
                    00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00
                    // Record 0x0005: serial number of the module
                    00 05
                    53 20 56 2d 4c 31 41 42 32 33 34 35 36 37 38 00
                    00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00
                    // Record 0x0001: name of the automation system
                    00 01
                    53 37 31 35 30 30 2f 45 54 32 30 30 4d 50 20 73
                    74 61 74 69 6f 6e 5f 31 00 00 00 00 00 00 00 00
                """
            }
        };

        async Task Client(int port)
        {
            var conn = new Plc(IPAddress.Loopback.ToString(), port, new TsapPair(new Tsap(1, 2), new Tsap(3, 4)));
            await conn.OpenAsync();
            var cpuInfo = await conn.ReadCpuInfoAsync();

            Assert.AreEqual("S71500/ET200MP station_1", cpuInfo.AutomationSystemName);
            Assert.IsNull(cpuInfo.ModuleName);
            Assert.IsNull(cpuInfo.PlantDesignation);
            Assert.IsNull(cpuInfo.Copyright);
            Assert.AreEqual("S V-L1AB2345678", cpuInfo.SerialNumber);
            Assert.AreEqual("CPU 1516-3 PN/DP", cpuInfo.ModuleTypeName);
            Assert.IsNull(cpuInfo.MemoryCardSerialNumber);
            Assert.IsNull(cpuInfo.LocationDesignation);
            conn.Close();
        }

        await Task.WhenAll(cs.Serve(out var port), Client(port));
    }

    [TestMethod, Timeout(1000)]
    public async Task Read_Cpu_Info_Ignores_Reserved_Words()
    {
        // The texts of 24 and 26 characters are followed by reserved words, which are not part of the text
        var cs = new CommunicationSequence {
            ConnectionOpenTemplates.ConnectionRequestConfirm,
            ConnectionOpenTemplates.CommunicationSetup,
            {
                SzlTemplates.ReadSzlRequest,
                """
                    // TPKT
                    03 00 00 f5

                    // COTP
                    02 f0 80

                    // S7 SZL response
                    32 07 00 00 PDU1 PDU2 00 0c 00 d8
                    // Parameter, last data unit
                    00 01 12 08 12 84 01 01 00 00 00 00
                    // Data, length 212
                    ff 09 00 d4
                    // SZL-ID 0x001C, index 0x0000, record length 34, 6 records
                    00 1c 00 00 00 22 00 06
                    // Record 0x0001: name of 24 characters, reserved words
                    00 01
                    53 37 31 35 30 30 2f 45 54 32 30 30 4d 50 20 73
                    74 61 74 69 6f 6e 5f 31 ff ff ff ff ff ff ff ff
                    // Record 0x0002: name padded with NUL, reserved words
                    00 02
                    50 4c 43 5f 31 00 00 00 00 00 00 00 00 00 00 00
                    00 00 00 00 00 00 00 00 ff ff ff ff ff ff ff ff
                    // Record 0x0003: plant designation of 32 characters
                    00 03
                    50 6c 61 6e 74 20 31 20 2f 20 48 61 6c 6c 20 32
                    20 2f 20 4c 69 6e 65 20 34 20 2f 20 43 65 6c 6c
                    // Record 0x0004: copyright of 26 characters, reserved words
                    00 04
                    43 6f 70 79 72 69 67 68 74 20 28 43 29 20 45 78
                    61 6d 70 6c 65 20 4c 74 64 2e ff ff ff ff ff ff
                    // Record 0x0005: serial number padded with NUL, reserved words
                    00 05
                    53 20 56 2d 4c 31 41 42 32 33 34 35 36 37 38 00
                    00 00 00 00 00 00 00 00 ff ff ff ff ff ff ff ff
                    // Record 0x000b: location designation of 32 characters
                    00 0b
                    42 75 69 6c 64 69 6e 67 20 33 2c 20 52 6f 6f 6d
                    20 32 2e 31 34 2c 20 43 61 62 69 6e 65 74 20 37
                """
            }
        };

        async Task Client(int port)
        {
            var conn = new Plc(IPAddress.Loopback.ToString(), port, new TsapPair(new Tsap(1, 2), new Tsap(3, 4)));
            await conn.OpenAsync();
            var cpuInfo = await conn.ReadCpuInfoAsync();

            Assert.AreEqual("S71500/ET200MP station_1", cpuInfo.AutomationSystemName);
            Assert.AreEqual("PLC_1", cpuInfo.ModuleName);
            Assert.AreEqual("Plant 1 / Hall 2 / Line 4 / Cell", cpuInfo.PlantDesignation);
            Assert.AreEqual("Copyright (C) Example Ltd.", cpuInfo.Copyright);
            Assert.AreEqual("S V-L1AB2345678", cpuInfo.SerialNumber);
            Assert.AreEqual("Building 3, Room 2.14, Cabinet 7", cpuInfo.LocationDesignation);
            conn.Close();
        }

        await Task.WhenAll(cs.Serve(out var port), Client(port));
    }

    // The errors of the SZL read are tested in ReadSzl, this checks that ReadCpuInfo passes them on
    [TestMethod, Timeout(1000)]
    public Task Read_Cpu_Info_Rejected_By_Plc() => AssertReadCpuInfoThrowsPlcException("""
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
    """, ErrorCode.ReadData, "Failed to read SZL-ID 0x001C, index 0x0000: The PLC returned error code 0xD401.");

    [TestMethod, Timeout(1000)]
    public Task Read_Cpu_Info_Record_Too_Short() => AssertReadCpuInfoThrowsPlcException("""
        // TPKT
        03 00 00 2a

        // COTP
        02 f0 80

        // S7 SZL response
        32 07 00 00 PDU1 PDU2 00 0c 00 0d
        00 01 12 08 12 84 01 01 00 00 00 00
        ff 09 00 09
        // Record length 1, 1 record, too short for the index of the record
        00 1c 00 00 00 01 00 01
        00
    """, ErrorCode.WrongNumberReceivedBytes,
        "Failed to read SZL-ID 0x001C, index 0x0000: Record length 1 is too short for the record index.");

    private static Task AssertReadCpuInfoThrowsPlcException(string response, ErrorCode errorCode, string message) =>
        SzlTemplates.AssertReadThrowsPlcException(conn => conn.ReadCpuInfoAsync(), response, errorCode, message);

    private static void AssertS7300CpuInfo(CpuInfo cpuInfo)
    {
        Assert.AreEqual("SIMATIC 300(1)", cpuInfo.AutomationSystemName);
        Assert.AreEqual("CPU 317-2 PN/DP", cpuInfo.ModuleName);
        Assert.AreEqual("Line 4", cpuInfo.PlantDesignation);
        Assert.AreEqual("Copyright (C) Example Ltd.", cpuInfo.Copyright);
        Assert.AreEqual("S C-X4U421302009", cpuInfo.SerialNumber);
        Assert.AreEqual("CPU 317-2 PN/DP", cpuInfo.ModuleTypeName);
        Assert.AreEqual("MMC 5D0A41C8", cpuInfo.MemoryCardSerialNumber);
        Assert.AreEqual("", cpuInfo.LocationDesignation);
    }
}
