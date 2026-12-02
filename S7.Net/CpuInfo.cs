using System;

namespace S7.Net;

/// <summary>
/// The identification of a CPU, read from the component identification in the system status list
/// (SZL-ID 0x001C).
/// </summary>
/// <remarks>
/// Each property is read from the data record with the SZL index given in its description. A property is
/// <see langword="null"/> if the CPU did not return that data record. Trailing NUL characters and spaces
/// are removed from the values.
/// </remarks>
public sealed class CpuInfo
{
    /// <summary>
    /// The SZL-ID of the component identification.
    /// </summary>
    internal const ushort SzlId = 0x001C;

    /// <summary>
    /// The SZL index used to read the component identification.
    /// </summary>
    internal const ushort SzlIndex = 0x0000;

    private CpuInfo()
    {
    }

    /// <summary>
    /// Gets the name of the automation system (SZL index 0x0001).
    /// </summary>
    public string? AutomationSystemName { get; private set; }

    /// <summary>
    /// Gets the name of the module (SZL index 0x0002).
    /// </summary>
    public string? ModuleName { get; private set; }

    /// <summary>
    /// Gets the plant designation of the module (SZL index 0x0003).
    /// </summary>
    public string? PlantDesignation { get; private set; }

    /// <summary>
    /// Gets the copyright entry (SZL index 0x0004).
    /// </summary>
    public string? Copyright { get; private set; }

    /// <summary>
    /// Gets the serial number of the module (SZL index 0x0005).
    /// </summary>
    public string? SerialNumber { get; private set; }

    /// <summary>
    /// Gets the module type name, for example "CPU 315-2 PN/DP" (SZL index 0x0007).
    /// </summary>
    public string? ModuleTypeName { get; private set; }

    /// <summary>
    /// Gets the serial number of the memory card (SZL index 0x0008).
    /// </summary>
    public string? MemoryCardSerialNumber { get; private set; }

    /// <summary>
    /// Gets the location designation of the module (SZL index 0x000B).
    /// </summary>
    public string? LocationDesignation { get; private set; }

    /// <summary>
    /// Creates the identification of a CPU from the data records of the component identification.
    /// </summary>
    /// <param name="records">The data records, each of which starts with its index.</param>
    /// <returns>The identification of the CPU.</returns>
    internal static CpuInfo FromSzlRecords(byte[][] records)
    {
        var cpuInfo = new CpuInfo();

        // The records are identified by their index, CPUs don't necessarily return all of them
        foreach (var record in records)
        {
            if (record.Length < 2)
            {
                throw new PlcException(ErrorCode.WrongNumberReceivedBytes,
                    $"Failed to read SZL-ID 0x{SzlId:X4}, index 0x{SzlIndex:X4}: Record length {record.Length} is too short for the record index.");
            }

            // The texts of 24 and 26 characters are followed by reserved words
            switch (record[0] << 8 | record[1])
            {
                case 0x0001:
                    cpuInfo.AutomationSystemName = GetText(record, 24);
                    break;
                case 0x0002:
                    cpuInfo.ModuleName = GetText(record, 24);
                    break;
                case 0x0003:
                    cpuInfo.PlantDesignation = GetText(record, 32);
                    break;
                case 0x0004:
                    cpuInfo.Copyright = GetText(record, 26);
                    break;
                case 0x0005:
                    cpuInfo.SerialNumber = GetText(record, 24);
                    break;
                case 0x0007:
                    cpuInfo.ModuleTypeName = GetText(record, 32);
                    break;
                case 0x0008:
                    cpuInfo.MemoryCardSerialNumber = GetText(record, 32);
                    break;
                case 0x000B:
                    cpuInfo.LocationDesignation = GetText(record, 32);
                    break;
            }
        }

        return cpuInfo;
    }

    /// <summary>
    /// Decodes the text of a component identification record, without trailing NUL characters and spaces.
    /// </summary>
    /// <param name="record">The data record, which starts with the index.</param>
    /// <param name="textLength">The length of the text that follows the index, any further bytes are reserved.</param>
    private static string GetText(byte[] record, int textLength)
    {
        var text = new byte[Math.Min(textLength, record.Length - 2)];
        Array.Copy(record, 2, text, 0, text.Length);

        return Types.String.FromByteArray(text).TrimEnd('\0', ' ');
    }
}
