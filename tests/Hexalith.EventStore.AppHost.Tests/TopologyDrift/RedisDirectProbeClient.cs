using System.Globalization;
using System.Net.Sockets;
using System.Text;

namespace Hexalith.EventStore.AppHost.Tests.TopologyDrift;

/// <summary>
/// Minimal zero-dependency RESP2 TCP client for verifying persisted Redis state-store DB 0–3
/// and Redis Streams broker end-states in local live <c>daprd</c> drift tests.
/// </summary>
internal sealed class RedisDirectProbeClient : IDisposable
{
    private readonly TcpClient _client;
    private readonly NetworkStream _stream;

    /// <summary>
    /// Connects to a local Redis server over TCP.
    /// </summary>
    /// <param name="host">The Redis hostname or loopback address.</param>
    /// <param name="port">The Redis TCP port.</param>
    public RedisDirectProbeClient(string host = "127.0.0.1", int port = 6379)
    {
        _client = new TcpClient();
        _client.Connect(host, port);
        _client.ReceiveTimeout = 3000;
        _client.SendTimeout = 3000;
        _stream = _client.GetStream();
    }

    /// <summary>
    /// Checks whether a local Redis endpoint responds to <c>PING</c> with <c>PONG</c>.
    /// </summary>
    /// <param name="host">The Redis host.</param>
    /// <param name="port">The Redis port.</param>
    /// <returns><see langword="true"/> when Redis responds <c>PONG</c>; otherwise <see langword="false"/>.</returns>
    public static bool IsReachable(string host = "127.0.0.1", int port = 6379)
    {
        try
        {
            using RedisDirectProbeClient probe = new(host, port);
            object? reply = probe.ExecuteCommand("PING");
            return string.Equals(reply as string, "PONG", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Selects a Redis logical database index (0–15).
    /// </summary>
    /// <param name="database">The logical Redis database number.</param>
    public void SelectDatabase(int database)
    {
        object? reply = ExecuteCommand("SELECT", database.ToString(CultureInfo.InvariantCulture));
        if (!string.Equals(reply as string, "OK", StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Redis SELECT {database} failed: {reply}");
        }
    }

    /// <summary>
    /// Checks whether a key exists in the specified Redis database.
    /// </summary>
    /// <param name="database">The logical Redis database number.</param>
    /// <param name="key">The exact Redis key.</param>
    /// <returns><see langword="true"/> if the key exists; otherwise <see langword="false"/>.</returns>
    public bool KeyExists(int database, string key)
    {
        SelectDatabase(database);
        object? reply = ExecuteCommand("EXISTS", key);
        return reply is long count && count > 0;
    }

    /// <summary>
    /// Reads a Dapr state entry stored in a Redis hash (<c>HGET key data</c>) or string (<c>GET key</c>).
    /// </summary>
    /// <param name="database">The logical Redis database number.</param>
    /// <param name="key">The exact Redis key.</param>
    /// <returns>The stored value string, or <see langword="null"/> if the key does not exist.</returns>
    public string? ReadDaprStateValue(int database, string key)
    {
        SelectDatabase(database);
        string? keyType = ExecuteCommand("TYPE", key) as string;
        return keyType switch
        {
            "hash" => ExecuteCommand("HGET", key, "data") as string,
            "string" => ExecuteCommand("GET", key) as string,
            _ => null,
        };
    }

    /// <summary>
    /// Finds keys matching a glob pattern in the specified Redis database.
    /// </summary>
    /// <param name="database">The logical Redis database number.</param>
    /// <param name="pattern">The Redis glob pattern.</param>
    /// <returns>The matching key names.</returns>
    public IReadOnlyList<string> FindKeys(int database, string pattern)
    {
        SelectDatabase(database);
        object? reply = ExecuteCommand("KEYS", pattern);
        if (reply is object?[] array)
        {
            return array.OfType<string>().Order(StringComparer.Ordinal).ToList();
        }

        return [];
    }

    /// <summary>
    /// Returns the number of entries in a Redis Stream (used by <c>pubsub.redis</c>).
    /// </summary>
    /// <param name="database">The logical Redis database number.</param>
    /// <param name="streamKey">The Redis stream key (topic name).</param>
    /// <returns>The entry count in the stream.</returns>
    public long GetStreamLength(int database, string streamKey)
    {
        SelectDatabase(database);
        object? reply = ExecuteCommand("XLEN", streamKey);
        return reply is long length ? length : 0;
    }

    /// <summary>
    /// Returns the newest Redis Stream entry ID, or <see langword="null"/> when the stream does not exist or is empty.
    /// </summary>
    /// <param name="database">The logical Redis database number.</param>
    /// <param name="streamKey">The Redis stream key.</param>
    /// <returns>The latest stream entry ID, or <see langword="null"/>.</returns>
    public string? GetLastStreamEntryId(int database, string streamKey)
    {
        SelectDatabase(database);
        object? reply = ExecuteCommand("XREVRANGE", streamKey, "+", "-", "COUNT", "1");
        if (reply is object?[] outer && outer.Length > 0 && outer[0] is object?[] entry && entry.Length > 0)
        {
            return entry[0] as string;
        }

        return null;
    }

    /// <summary>
    /// Removes all Redis Stream entries added strictly after <paramref name="lastIdBefore"/>, or deletes
    /// the entire stream key when <paramref name="lastIdBefore"/> is <see langword="null"/>.
    /// </summary>
    /// <param name="database">The logical Redis database number.</param>
    /// <param name="streamKey">The Redis stream key.</param>
    /// <param name="lastIdBefore">The stream ID captured before the test, or <see langword="null"/> if the stream was absent/empty.</param>
    public void DeleteStreamEntriesAfter(int database, string streamKey, string? lastIdBefore)
    {
        SelectDatabase(database);
        if (string.IsNullOrEmpty(lastIdBefore))
        {
            _ = ExecuteCommand("DEL", streamKey);
            return;
        }

        object? reply = ExecuteCommand("XRANGE", streamKey, $"({lastIdBefore}", "+");
        if (reply is object?[] entries && entries.Length > 0)
        {
            List<string> args = [streamKey];
            foreach (object? item in entries)
            {
                if (item is object?[] entry && entry.Length > 0 && entry[0] is string id)
                {
                    args.Add(id);
                }
            }

            if (args.Count > 1)
            {
                _ = ExecuteCommand(["XDEL", .. args]);
            }
        }
    }

    /// <summary>
    /// Deletes all keys matching a pattern in the specified Redis database (used for test cleanup).
    /// </summary>
    /// <param name="database">The logical Redis database number.</param>
    /// <param name="pattern">The Redis glob pattern to clean up.</param>
    public void DeleteKeysByPattern(int database, string pattern)
    {
        IReadOnlyList<string> keys = FindKeys(database, pattern);
        foreach (string key in keys)
        {
            _ = ExecuteCommand("DEL", key);
        }
    }

    /// <summary>
    /// Deletes a specific key in the specified Redis database.
    /// </summary>
    /// <param name="database">The logical Redis database number.</param>
    /// <param name="key">The exact Redis key.</param>
    public void DeleteKey(int database, string key)
    {
        SelectDatabase(database);
        _ = ExecuteCommand("DEL", key);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _stream.Dispose();
        _client.Dispose();
    }

    private object? ExecuteCommand(params string[] args)
    {
        StringBuilder sb = new();
        _ = sb.Append(CultureInfo.InvariantCulture, $"*{args.Length}\r\n");
        foreach (string arg in args)
        {
            byte[] utf8 = Encoding.UTF8.GetBytes(arg);
            _ = sb.Append(CultureInfo.InvariantCulture, $"${utf8.Length}\r\n");
            _ = sb.Append(arg);
            _ = sb.Append("\r\n");
        }

        byte[] payload = Encoding.UTF8.GetBytes(sb.ToString());
        _stream.Write(payload, 0, payload.Length);
        _stream.Flush();

        return ReadRespValue();
    }

    private object? ReadRespValue()
    {
        int prefix = _stream.ReadByte();
        if (prefix < 0)
        {
            throw new IOException("Unexpected EOF while reading Redis RESP response.");
        }

        return (char)prefix switch
        {
            '+' => ReadLine(),
            '-' => throw new InvalidOperationException($"Redis error: {ReadLine()}"),
            ':' => long.Parse(ReadLine(), NumberStyles.Integer, CultureInfo.InvariantCulture),
            '$' => ReadBulkString(),
            '*' => ReadArray(),
            _ => throw new InvalidDataException($"Unsupported RESP prefix byte '{(char)prefix}'."),
        };
    }

    private string? ReadBulkString()
    {
        int length = int.Parse(ReadLine(), NumberStyles.Integer, CultureInfo.InvariantCulture);
        if (length < 0)
        {
            return null;
        }

        byte[] buffer = new byte[length];
        int offset = 0;
        while (offset < length)
        {
            int read = _stream.Read(buffer, offset, length - offset);
            if (read <= 0)
            {
                throw new IOException("Unexpected EOF while reading Redis bulk string.");
            }

            offset += read;
        }

        // Consume trailing CRLF.
        _ = _stream.ReadByte();
        _ = _stream.ReadByte();
        return Encoding.UTF8.GetString(buffer);
    }

    private object?[] ReadArray()
    {
        int count = int.Parse(ReadLine(), NumberStyles.Integer, CultureInfo.InvariantCulture);
        if (count < 0)
        {
            return [];
        }

        object?[] items = new object?[count];
        for (int i = 0; i < count; i++)
        {
            items[i] = ReadRespValue();
        }

        return items;
    }

    private string ReadLine()
    {
        List<byte> bytes = [];
        while (true)
        {
            int b = _stream.ReadByte();
            if (b < 0)
            {
                throw new IOException("Unexpected EOF while reading Redis RESP line.");
            }

            if (b == '\r')
            {
                int lf = _stream.ReadByte();
                if (lf == '\n')
                {
                    break;
                }

                bytes.Add((byte)'\r');
                if (lf >= 0)
                {
                    bytes.Add((byte)lf);
                }

                continue;
            }

            bytes.Add((byte)b);
        }

        return Encoding.UTF8.GetString(bytes.ToArray());
    }
}
