using System.Text.Json;
using System.Text.Json.Serialization;

namespace Helpdesk.API.Extensions
{
    // The database stores every date in UTC, but values read back from SQL Server carry no time zone.
    // Without this they would be sent as "2026-12-08T10:30:00" and a browser would treat that as
    // local time. Marking them UTC sends "2026-12-08T10:30:00Z", so users see their own local time.
    public class UtcDateTimeConverter : JsonConverter<DateTime>
    {
        public override DateTime Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            return reader.GetDateTime().ToUniversalTime();
        }

        public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options)
        {
            writer.WriteStringValue(
                value.Kind == DateTimeKind.Local
                    ? value.ToUniversalTime()
                    : DateTime.SpecifyKind(value, DateTimeKind.Utc));
        }
    }
}
