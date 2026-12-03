#nullable enable

using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.WebUtilities;

namespace Application.Posts;

internal record PostCursor(
	[property: JsonRequired] DateTime CreatedAt,
	[property: JsonRequired] Guid Id,
	[property: JsonRequired] PostSort Sort)
{
	public string Encode() => WebEncoders.Base64UrlEncode(JsonSerializer.SerializeToUtf8Bytes(this));

	public static PostCursor? Decode(string value)
	{
		if (value.Length > 512)
			return null;

		try
		{
			var cursor = JsonSerializer.Deserialize<PostCursor>(WebEncoders.Base64UrlDecode(value));
			return cursor is { CreatedAt.Kind: DateTimeKind.Utc } && cursor.Id != Guid.Empty ? cursor : null;
		}
		catch (FormatException)
		{
			return null;
		}
		catch (JsonException)
		{
			return null;
		}
	}
}
