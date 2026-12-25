using System.Text.Json;
using System.Text.Json.Serialization;
using GameKnights.People.Contracts;

namespace GameKnights.Api.Endpoints;

/// <summary>
/// How a request's night presentation is read (#113): an unknown one becomes a value that is none of the presentations, so the
/// operation refuses it as <c>presentation-unknown</c>, in its own order, rather than the whole request failing to read.
/// </summary>
public sealed class NightPresentationInRequests : JsonConverter<NightPresentation>
{
    private const NightPresentation Unknown = (NightPresentation)(-1);

    public override NightPresentation Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String)
        {
            return NightPresentationName.Parse(reader.GetString()) ?? Unknown;
        }

        // The serializer hands over the whole value, though the request may still be arriving: Skip refuses that, TrySkip does not.
        reader.TrySkip();
        return Unknown;
    }

    public override void Write(Utf8JsonWriter writer, NightPresentation value, JsonSerializerOptions options) =>
        writer.WriteStringValue(NightPresentationName.Of(value));
}
