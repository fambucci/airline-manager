using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AirlineManager.Sim;

/// <summary>Writes a running game to a compressed JSON file and reads it back, random-number state included,
/// so a loaded game plays on exactly as it would have.</summary>
public static class SaveGame
{
    public const int Version = 1;

    public sealed class Header
    {
        public int Version;
        public string Airline, Date, Saved;
        public int Turn;
        public double Cash;
    }

    sealed class File
    {
        public Header Header;
        public int RandState;
        public int EngineSeed;
        public GameState State;
    }

    static readonly JsonSerializerOptions Opts = new()
    {
        IncludeFields = true,
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new OrderedMapConverterFactory() },
    };

    public static void Write(string path, Engine e, GameState st, string dateText)
    {
        var me = e.Me(st);
        var f = new File
        {
            Header = new Header { Version = Version, Airline = me.Name, Date = dateText, Turn = st.Turn, Cash = me.Cash, Saved = DateTime.Now.ToString("yyyy-MM-dd HH:mm") },
            RandState = e.Rand.State, State = st,
        };
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string tmp = path + ".tmp";
        using (var fs = System.IO.File.Create(tmp))
        using (var gz = new GZipStream(fs, CompressionLevel.Fastest))
            JsonSerializer.Serialize(gz, f, Opts);
        System.IO.File.Move(tmp, path, true);
    }

    /// <summary>Just the summary line (airline, date, cash) without loading the whole game.</summary>
    public static Header ReadHeader(string path)
    {
        if (!System.IO.File.Exists(path)) return null;
        try
        {
            using var fs = System.IO.File.OpenRead(path);
            using var gz = new GZipStream(fs, CompressionMode.Decompress);
            using var doc = JsonDocument.Parse(gz);
            return doc.RootElement.GetProperty("Header").Deserialize<Header>(Opts);
        }
        catch { return null; }
    }

    /// <summary>Load a game into a fresh engine. Returns the state, or throws if the file is unreadable.</summary>
    public static GameState Read(string path, Engine e)
    {
        using var fs = System.IO.File.OpenRead(path);
        using var gz = new GZipStream(fs, CompressionMode.Decompress);
        var f = JsonSerializer.Deserialize<File>(gz, Opts) ?? throw new InvalidDataException("Empty save file");
        if (f.Header?.Version > Version) throw new InvalidDataException("This save is from a newer version of the game");
        e.Rand.State = f.RandState;
        f.State.PairIdx = null; f.State.RevCache = null;
        return f.State;
    }

    // OrderedMap keeps insertion order, so it is written as a list of [key, value] pairs.
    sealed class OrderedMapConverterFactory : JsonConverterFactory
    {
        public override bool CanConvert(Type t) => t.IsGenericType && t.GetGenericTypeDefinition() == typeof(OrderedMap<,>);
        public override JsonConverter CreateConverter(Type t, JsonSerializerOptions o) =>
            (JsonConverter)Activator.CreateInstance(typeof(OrderedMapConverter<,>).MakeGenericType(t.GetGenericArguments()));
    }

    sealed class OrderedMapConverter<TK, TV> : JsonConverter<OrderedMap<TK, TV>>
    {
        public override OrderedMap<TK, TV> Read(ref Utf8JsonReader r, Type t, JsonSerializerOptions o)
        {
            var m = new OrderedMap<TK, TV>();
            if (r.TokenType != JsonTokenType.StartArray) throw new JsonException();
            while (r.Read() && r.TokenType != JsonTokenType.EndArray)
            {
                r.Read(); var k = JsonSerializer.Deserialize<TK>(ref r, o);
                r.Read(); var v = JsonSerializer.Deserialize<TV>(ref r, o);
                r.Read(); // end of pair
                m[k] = v;
            }
            return m;
        }
        public override void Write(Utf8JsonWriter w, OrderedMap<TK, TV> m, JsonSerializerOptions o)
        {
            w.WriteStartArray();
            foreach (var kv in m)
            {
                w.WriteStartArray();
                JsonSerializer.Serialize(w, kv.Key, o);
                JsonSerializer.Serialize(w, kv.Value, o);
                w.WriteEndArray();
            }
            w.WriteEndArray();
        }
    }
}
