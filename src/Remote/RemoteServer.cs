using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using TrainGoesRight.ModKit.Core;

namespace TrainGoesRight.ModKit.Remote
{
    /// <summary>
    /// Newline-delimited JSON command server on localhost.
    /// Request:  {"id":1,"command":"train info"}
    /// Response: {"id":1,"ok":true,"output":"..."}
    /// </summary>
    public sealed class RemoteServer
    {
        private readonly ModKitMod _mod;
        private TcpListener _listener;
        private Thread _thread;
        private CancellationTokenSource _cts;
        private volatile bool _running;

        public RemoteServer(ModKitMod mod, int port)
        {
            _mod = mod;
            Port = port;
        }

        public int Port { get; private set; }

        public bool Running => _running;

        public void Start()
        {
            if (_running)
            {
                return;
            }

            try
            {
                _listener = new TcpListener(IPAddress.Loopback, Port);
                _listener.Start();
                _cts = new CancellationTokenSource();
                _running = true;
                _thread = new Thread(AcceptLoop) { IsBackground = true, Name = "TGR-ModKit-Remote" };
                _thread.Start();
                _mod.Print("Remote API listening on tcp://127.0.0.1:" + Port);
            }
            catch (Exception ex)
            {
                _running = false;
                _mod.Error("Remote server failed to start: " + ex.Message);
            }
        }

        public void Stop()
        {
            if (!_running)
            {
                return;
            }

            _running = false;
            try
            {
                _cts?.Cancel();
            }
            catch
            {
            }

            try
            {
                _listener?.Stop();
            }
            catch
            {
            }

            _listener = null;
            _thread = null;
            _cts?.Dispose();
            _cts = null;
        }

        private void AcceptLoop()
        {
            while (_running)
            {
                try
                {
                    var client = _listener.AcceptTcpClient();
                    ThreadPool.QueueUserWorkItem(_ => HandleClient(client));
                }
                catch (SocketException)
                {
                    if (_running)
                    {
                        Thread.Sleep(100);
                    }
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    if (_running)
                    {
                        _mod.Error("Remote accept error: " + ex.Message);
                    }
                }
            }
        }

        private void HandleClient(TcpClient client)
        {
            using (client)
            {
                try
                {
                    client.NoDelay = true;
                    using var stream = client.GetStream();
                    using var reader = new StreamReader(stream, new UTF8Encoding(false));
                    using var writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true };

                    string line;
                    while (_running && (line = reader.ReadLine()) != null)
                    {
                        if (string.IsNullOrWhiteSpace(line))
                        {
                            continue;
                        }

                        var id = JsonUtil.ExtractNumber(line, "id");
                        var command = JsonUtil.ExtractString(line, "command");
                        if (string.IsNullOrWhiteSpace(command))
                        {
                            command = line.Trim();
                        }

                        string output;
                        if (string.Equals(command, "ping", StringComparison.OrdinalIgnoreCase))
                        {
                            output = "pong";
                        }
                        else
                        {
                            output = _mod.Dispatcher.Invoke(() => _mod.RunCommand(command), 30000);
                        }

                        writer.WriteLine("{\"id\":" + id.ToString() +
                                         ",\"ok\":" + (!output.StartsWith("Error:", StringComparison.Ordinal) ? "true" : "false") +
                                         ",\"output\":\"" + JsonUtil.Escape(output) + "\"}");
                    }
                }
                catch (Exception ex)
                {
                    _mod.Error("Remote client error: " + ex.Message);
                }
            }
        }
    }

    internal static class JsonUtil
    {
        public static string Escape(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            var builder = new StringBuilder(value.Length + 16);
            foreach (var c in value)
            {
                switch (c)
                {
                    case '"': builder.Append("\\\""); break;
                    case '\\': builder.Append("\\\\"); break;
                    case '\n': builder.Append("\\n"); break;
                    case '\r': builder.Append("\\r"); break;
                    case '\t': builder.Append("\\t"); break;
                    default:
                        if (c < 32)
                        {
                            builder.Append("\\u").Append(((int)c).ToString("x4"));
                        }
                        else
                        {
                            builder.Append(c);
                        }

                        break;
                }
            }

            return builder.ToString();
        }

        public static long ExtractNumber(string json, string key)
        {
            if (string.IsNullOrEmpty(json) || string.IsNullOrEmpty(key))
            {
                return 0;
            }

            var token = "\"" + key + "\"";
            var index = json.IndexOf(token, StringComparison.OrdinalIgnoreCase);
            if (index < 0)
            {
                return 0;
            }

            index = json.IndexOf(':', index + token.Length);
            if (index < 0)
            {
                return 0;
            }

            index++;
            while (index < json.Length && char.IsWhiteSpace(json[index]))
            {
                index++;
            }

            var start = index;
            while (index < json.Length && (char.IsDigit(json[index]) || json[index] == '-'))
            {
                index++;
            }

            return long.TryParse(json.Substring(start, index - start), out var value) ? value : 0;
        }

        public static string ExtractString(string json, string key)
        {
            if (string.IsNullOrEmpty(json) || string.IsNullOrEmpty(key))
            {
                return null;
            }

            var token = "\"" + key + "\"";
            var index = json.IndexOf(token, StringComparison.OrdinalIgnoreCase);
            if (index < 0)
            {
                return null;
            }

            index = json.IndexOf(':', index + token.Length);
            if (index < 0)
            {
                return null;
            }

            index++;
            while (index < json.Length && char.IsWhiteSpace(json[index]))
            {
                index++;
            }

            if (index >= json.Length || json[index] != '"')
            {
                return null;
            }

            index++;
            var builder = new StringBuilder();
            var escaped = false;
            while (index < json.Length)
            {
                var c = json[index++];
                if (escaped)
                {
                    switch (c)
                    {
                        case 'n': builder.Append('\n'); break;
                        case 'r': builder.Append('\r'); break;
                        case 't': builder.Append('\t'); break;
                        case 'b': builder.Append('\b'); break;
                        case 'f': builder.Append('\f'); break;
                        case '"': builder.Append('"'); break;
                        case '\\': builder.Append('\\'); break;
                        case '/': builder.Append('/'); break;
                        case 'u':
                            if (index + 4 <= json.Length &&
                                int.TryParse(json.Substring(index, 4),
                                    System.Globalization.NumberStyles.HexNumber, null, out var code))
                            {
                                builder.Append((char)code);
                                index += 4;
                            }
                            break;
                        default:
                            builder.Append(c);
                            break;
                    }

                    escaped = false;
                    continue;
                }

                if (c == '\\')
                {
                    escaped = true;
                }
                else if (c == '"')
                {
                    return builder.ToString();
                }
                else
                {
                    builder.Append(c);
                }
            }

            return builder.ToString();
        }
    }
}
