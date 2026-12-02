using System;
using System.Collections.Generic;
using System.Net;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using S7.Net.Protocol;
using S7.Net.Types;

namespace S7.Net.UnitTest.CommunicationTests;

/// <summary>
/// Blocking on a task of the async API (.Result, .Wait(), .GetAwaiter().GetResult()) must not deadlock
/// on a thread whose SynchronizationContext is not pumped while the thread is blocked, such as a UI thread.
/// </summary>
[TestClass]
public class SyncOverAsync
{
    [TestMethod, Timeout(5000)]
    public async Task ReadStatusAsync_Does_Not_Deadlock()
    {
        await AssertNoDeadlock(ReadStatus, plc => plc.ReadStatusAsync());
    }

    [TestMethod, Timeout(5000)]
    public async Task ReadClockAsync_Does_Not_Deadlock()
    {
        await AssertNoDeadlock(ReadClock, plc => plc.ReadClockAsync());
    }

    [TestMethod, Timeout(5000)]
    public async Task WriteClockAsync_Does_Not_Deadlock()
    {
        await AssertNoDeadlock(WriteClock, plc => plc.WriteClockAsync(new System.DateTime(2014, 08, 20, 11, 59, 43, 912)));
    }

    [TestMethod, Timeout(5000)]
    public async Task ReadBytesAsync_Does_Not_Deadlock()
    {
        await AssertNoDeadlock(ReadWord, plc => plc.ReadBytesAsync(DataType.DataBlock, 1, 0, 2));
    }

    [TestMethod, Timeout(5000)]
    public async Task ReadMultipleVarsAsync_Does_Not_Deadlock()
    {
        var dataItems = new List<DataItem>
        {
            new DataItem { DataType = DataType.DataBlock, DB = 1, StartByteAdr = 0, VarType = VarType.Word, Count = 1 }
        };

        await AssertNoDeadlock(ReadWord, plc => plc.ReadMultipleVarsAsync(dataItems));
    }

    private static async Task AssertNoDeadlock(RequestResponsePair requestResponse, Func<Plc, Task> operation)
    {
        var cs = new CommunicationSequence
        {
            ConnectionOpenTemplates.ConnectionRequestConfirm,
            ConnectionOpenTemplates.CommunicationSetup,
            requestResponse
        };

        async Task Client(int port)
        {
            var conn = new Plc(IPAddress.Loopback.ToString(), port, new TsapPair(new Tsap(1, 2), new Tsap(3, 4)));
            await conn.OpenAsync();

            // Start the operation and block on it on a thread whose SynchronizationContext never runs
            // posted callbacks, like a UI thread that blocks on .Result.
            Exception error = null;
            var thread = new Thread(() =>
            {
                SynchronizationContext.SetSynchronizationContext(new BlockedSynchronizationContext());
                try
                {
                    operation(conn).GetAwaiter().GetResult();
                }
                catch (Exception e)
                {
                    error = e;
                }
            }) { IsBackground = true };

            thread.Start();

            Assert.IsTrue(thread.Join(System.TimeSpan.FromSeconds(3)),
                "Blocking call did not return, deadlock on the blocked SynchronizationContext.");
            if (error != null) ExceptionDispatchInfo.Capture(error).Throw();

            conn.Close();
        }

        await Task.WhenAll(cs.Serve(out var port), Client(port));
    }

    /// <summary>
    /// Behaves like the context of a blocked UI thread: posted callbacks never run.
    /// </summary>
    private class BlockedSynchronizationContext : SynchronizationContext
    {
        public override void Post(SendOrPostCallback d, object state)
        {
        }
    }

    private static RequestResponsePair ReadStatus { get; } = new RequestResponsePair(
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
    );

    private static RequestResponsePair ReadClock { get; } = new RequestResponsePair(
        """
            // TPKT
            03 00 00 1d

            // COTP
            02 f0 80

            // S7 read clock
            32 07 00 00 PDU1 PDU2 00 08 00 04
            00 01 12 04 11 47 01 00
            0a 00 00 00
        """,
        """
            // TPKT
            03 00 00 2b

            // COTP
            02 f0 80

            // S7 read clock response
            32 07 00 00 PDU1 PDU2 00 0c 00 0e
            00 01 12 08 12 87 01 01 00 00 00 00
            ff 09 00 0a 00 19 14 08 20 11 59 43 91 24
        """
    );

    private static RequestResponsePair WriteClock { get; } = new RequestResponsePair(
        """
            // TPKT
            03 00 00 27

            // COTP
            02 f0 80

            // S7 write clock
            32 07 00 00 PDU1 PDU2 00 08 00 0e
            00 01 12 04 11 47 02 00
            ff 09 00 0a 00 19 14 08 20 11 59 43 91 24
        """,
        """
            // TPKT
            03 00 00 21

            // COTP
            02 f0 80

            // S7 write clock response
            32 07 00 00 PDU1 PDU2 00 0c 00 04
            00 01 12 08 12 87 02 01 00 00 00 00
            0a 00 00 00
        """
    );

    private static RequestResponsePair ReadWord { get; } = new RequestResponsePair(
        """
            // TPKT
            03 00 00 1f

            // COTP
            02 f0 80

            // S7 read var, DB1.DBW0
            32 01 00 00 PDU1 PDU2 00 0e 00 00
            04 01 12 0a 10 02 00 02 00 01 84 00 00 00
        """,
        """
            // TPKT
            03 00 00 1b

            // COTP
            02 f0 80

            // S7 read var response
            32 03 00 00 PDU1 PDU2 00 02 00 06 00 00
            04 01 ff 04 00 10 12 34
        """
    );
}
