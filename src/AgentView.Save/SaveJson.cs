using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;
using AgentView.Core.Types;

namespace AgentView.Save;

/// <summary>Serializer options for save.json: snake_case keys, EventCursor plan 1/plan 2 shapes and seen_ids [total, ts] pairs.</summary>
internal static class SaveJson
{
    internal static JsonSerializerOptions Options { get; } = CreateOptions();

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
            DefaultIgnoreCondition = JsonIgnoreCondition.Never,
        };
        options.Converters.Add(new EventCursorConverter());
        options.Converters.Add(new SeenIdEntryConverter());
        return options;
    }

    private sealed class EventCursorConverter : JsonConverter<EventCursor>
    {
        public override EventCursor? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.Null)
            {
                return null;
            }

            if (reader.TokenType != JsonTokenType.StartObject)
            {
                throw new JsonException("event_cursor must be an object.");
            }

            string? file = null;
            string? date = null;
            long offset = 0;
            Dictionary<string, long>? offsets = null;
            while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
            {
                string name = reader.GetString() ?? string.Empty;
                reader.Read();
                switch (name)
                {
                    case "file":
                        file = reader.GetString();
                        break;
                    case "offset":
                        offset = reader.GetInt64();
                        break;
                    case "date":
                        date = reader.GetString();
                        break;
                    case "offsets":
                        offsets = JsonSerializer.Deserialize<Dictionary<string, long>>(ref reader, options);
                        break;
                    default:
                        reader.Skip();
                        break;
                }
            }

            return new EventCursor(file, offset, date, offsets);
        }

        public override void Write(Utf8JsonWriter writer, EventCursor value, JsonSerializerOptions options)
        {
            // An empty cursor (no event file seen yet, e.g. SeekEnd on an empty folder) has neither plan 1 nor plan 2 shape;
            // it is stored as JSON null, which the save schema allows and Load maps back to EventCursor == null (PM decision 29).
            if (IsEmpty(value))
            {
                writer.WriteNullValue();
                return;
            }

            writer.WriteStartObject();
            if (value.Offsets is null)
            {
                writer.WriteString("file", value.File);
                writer.WriteNumber("offset", value.Offset);
            }
            else
            {
                writer.WriteString("date", value.Date);
                writer.WriteStartObject("offsets");
                foreach (KeyValuePair<string, long> pair in value.Offsets)
                {
                    writer.WriteNumber(pair.Key, pair.Value);
                }

                writer.WriteEndObject();
            }

            writer.WriteEndObject();
        }
    }

    internal static bool IsEmpty(EventCursor cursor) =>
        cursor.File is null && cursor.Date is null && (cursor.Offsets is null || cursor.Offsets.Count == 0);

    private sealed class SeenIdEntryConverter : JsonConverter<SeenIdEntry>
    {
        public override SeenIdEntry? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType != JsonTokenType.StartArray)
            {
                throw new JsonException("seen_ids values must be [total, ts].");
            }

            reader.Read();
            long total = reader.GetInt64();
            reader.Read();
            long ts = reader.GetInt64();
            reader.Read();
            if (reader.TokenType != JsonTokenType.EndArray)
            {
                throw new JsonException("seen_ids values must have exactly two numbers.");
            }

            return new SeenIdEntry(total, ts);
        }

        public override void Write(Utf8JsonWriter writer, SeenIdEntry value, JsonSerializerOptions options)
        {
            writer.WriteStartArray();
            writer.WriteNumberValue(value.Total);
            writer.WriteNumberValue(value.LastTs);
            writer.WriteEndArray();
        }
    }
}
