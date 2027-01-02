// A trial, no part of PocketWasm: an answer of a server that never ends, such as server-sent events, given in pieces over UnityWebRequest. The other way each message is a request of its own.
#if PIECES
namespace Connections
{
    using System;
    using System.Collections.Generic;
    using PocketWasm;
    using UnityEngine.Networking;

    public sealed class Pieces : DownloadHandlerScript
    {
        readonly Queue<byte[]> came = new Queue<byte[]>();
        UnityWebRequest request;

        protected override bool ReceiveData(byte[] data, int length)
        {
            came.Enqueue(new ReadOnlySpan<byte>(data, 0, length).ToArray());
            return true;
        }

        public static Imports AddTo(Imports to)
        {
            var open = new List<Pieces>();
            to.Add("pieces", "open", "ii:i", c =>
            {
                var one = new Pieces();
                one.request = new UnityWebRequest(c.Text(0), "GET", one, null);
                one.request.SendWebRequest();
                open.Add(one);
                return open.Count;
            });
            // next(connection, into, room): how many bytes; 0 none now, -1 it has ended.
            to.Add("pieces", "next", "iii:i", c =>
            {
                Pieces one = open[c.Int(0) - 1];
                if (one.came.Count == 0)
                    return one.request.isDone ? -1 : 0;
                byte[] it = one.came.Dequeue();
                c.Memory.Write(c.Int(1), it);
                return it.Length;
            });
            to.Add("pieces", "close", "i:", c =>
            {
                open[c.Int(0) - 1].request.Abort();
                return 0;
            });
            return to;
        }
    }
}
#endif
