using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

/// <summary>A tiny fake Nightscout server on 127.0.0.1 for one synthetic person. Serves /pebble, /api/v1/entries/sgv.json and
/// /api/v1/entries/current.json from a value the test sets. Records every request with a monotonic timestamp.</summary>
namespace GlucoPC.Tests {
class FakeNs
{
    public readonly int Port; public volatile int Mgdl; public volatile int Requests;
    public readonly List<string> Log = new List<string>();
    public Func<double> Clock;
    public long ValueTime; // epoch ms of the newest reading; 0 = one minute before now
    readonly TcpListener l;
    public FakeNs(int port, int mgdl, Func<double> clock) { Port = port; Mgdl = mgdl; Clock = clock; l = new TcpListener(IPAddress.Loopback, port); l.Start(); new Thread(Loop) { IsBackground = true }.Start(); }
    public void Stop() { try { l.Stop(); } catch { } }
    public string Url { get { return "http://127.0.0.1:" + Port; } }
    static long Epoch() { return (long)(DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds; }
    void Loop()
    {
        while (true)
        {
            TcpClient c; try { c = l.AcceptTcpClient(); } catch { return; }
            ThreadPool.QueueUserWorkItem(_ => Serve(c));
        }
    }
    void Serve(TcpClient c)
    {
        try
        {
            using (c) using (var ns = c.GetStream())
            {
                var rd = new StreamReader(ns, Encoding.ASCII); string first = rd.ReadLine() ?? ""; string line;
                while (!string.IsNullOrEmpty(line = rd.ReadLine())) { }
                string path = first.Split(' ').Length > 1 ? first.Split(' ')[1] : "/";
                int v = Mgdl; long now = Epoch(); long last = ValueTime > 0 ? ValueTime : now - 60000;
                string body;
                if (path.StartsWith("/pebble")) body = "{\"status\":[{\"now\":" + now + "}],\"bgs\":[{\"sgv\":\"" + v + "\",\"trend\":4,\"direction\":\"Flat\",\"datetime\":" + last + "}]}";
                else if (path.StartsWith("/api/v1/entries/sgv.json"))
                {
                    var sb = new StringBuilder("["); for (int i = 0; i < 60; i++) { if (i > 0) sb.Append(','); sb.Append("{\"sgv\":" + v + ",\"date\":" + (last - i * 60000L) + ",\"direction\":\"Flat\",\"type\":\"sgv\"}"); } sb.Append(']'); body = sb.ToString();
                }
                else if (path.StartsWith("/api/v1/entries/current.json")) body = "[{\"sgv\":" + v + ",\"date\":" + last + ",\"direction\":\"Flat\",\"type\":\"sgv\"}]";
                else body = "{}";
                Interlocked.Increment(ref Requests);
                lock (Log) Log.Add(Clock().ToString("0") + " ms " + path.Split('?')[0] + " -> " + v);
                var b = Encoding.UTF8.GetBytes(body);
                var h = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: " + b.Length + "\r\nConnection: close\r\n\r\n");
                ns.Write(h, 0, h.Length); ns.Write(b, 0, b.Length);
            }
        }
        catch { }
    }
}
}
