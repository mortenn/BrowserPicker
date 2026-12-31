using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BrowserPicker.Common;

/// <summary>Enables System.Text.Json to deserialize <see cref="DefaultSetting"/> via its primary constructor.</summary>
internal sealed class DefaultSettingJsonConverter : JsonConverter<DefaultSetting>
{
	/// <inheritdoc />
	public override DefaultSetting Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
	{
		MatchType type = default;
		string? pattern = null;
		string? browser = null;
		string? profile = null;
		string? sourceApp = null;
		var enabled = true;
		IReadOnlyDictionary<string, bool>? schedules = null;
		var privateMode = false;
		var action = RuleAction.Open;
		string? arguments = null;

		if (reader.TokenType != JsonTokenType.StartObject)
		{
			throw new JsonException();
		}

		while (reader.Read())
		{
			if (reader.TokenType == JsonTokenType.EndObject)
			{
				break;
			}
			if (reader.TokenType != JsonTokenType.PropertyName)
			{
				continue;
			}
			var name = reader.GetString();
			reader.Read();
			switch (name)
			{
				case "Type":
					var typeStr = reader.GetString();
					if (!string.IsNullOrEmpty(typeStr) && Enum.TryParse<MatchType>(typeStr, true, out var parsedType))
						type = parsedType;
					break;
				case "Pattern":
					pattern = reader.GetString();
					break;
				case "Browser":
					browser = reader.GetString();
					break;
				case "Profile":
					profile = reader.GetString();
					break;
				case "SourceApp":
					sourceApp = reader.GetString();
					break;
				case "Enabled":
					enabled = reader.TokenType != JsonTokenType.False;
					reader.Skip();
					break;
				case "Schedules":
					schedules = ReadSchedules(ref reader);
					break;
				case "PrivateMode":
					privateMode = reader.TokenType == JsonTokenType.True;
					reader.Skip();
					break;
				case "Action":
					var actionStr = reader.TokenType == JsonTokenType.String ? reader.GetString() : null;
					if (
						!string.IsNullOrEmpty(actionStr)
						&& Enum.TryParse<RuleAction>(actionStr, true, out var parsedAction)
						&& Enum.IsDefined(parsedAction)
					)
						action = parsedAction;
					reader.Skip();
					break;
				case "Arguments":
					arguments = reader.TokenType == JsonTokenType.String ? reader.GetString() : null;
					reader.Skip();
					break;
				default:
					reader.Skip();
					break;
			}
		}

		return new DefaultSetting(type, pattern, browser, profile, sourceApp)
		{
			Enabled = enabled,
			Schedules = schedules,
			PrivateMode = privateMode,
			Action = action,
			Arguments = arguments,
		};
	}

	/// <summary>
	/// Reads the schedules of a rule. Entries that are neither true nor false are left out.
	/// </summary>
	private static Dictionary<string, bool>? ReadSchedules(ref Utf8JsonReader reader)
	{
		if (reader.TokenType != JsonTokenType.StartObject)
		{
			reader.Skip();
			return null;
		}

		var schedules = new Dictionary<string, bool>();
		while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
		{
			var scheduleId = reader.GetString()!;
			reader.Read();
			if (reader.TokenType is JsonTokenType.True or JsonTokenType.False)
			{
				schedules[scheduleId] = reader.GetBoolean();
			}
			reader.Skip();
		}
		return schedules;
	}

	/// <inheritdoc />
	public override void Write(Utf8JsonWriter writer, DefaultSetting value, JsonSerializerOptions options)
	{
		writer.WriteStartObject();
		writer.WriteString("Type", value.Type.ToString());
		writer.WriteString("Pattern", value.Pattern);
		writer.WriteString("Browser", value.Browser);
		if (value.Profile != null)
		{
			writer.WriteString("Profile", value.Profile);
		}
		if (value.SourceApp != null)
		{
			writer.WriteString("SourceApp", value.SourceApp);
		}
		if (!value.Enabled)
		{
			writer.WriteBoolean("Enabled", false);
		}
		if (value.Schedules != null)
		{
			writer.WriteStartObject("Schedules");
			foreach (var (scheduleId, enabledDuring) in value.Schedules)
			{
				writer.WriteBoolean(scheduleId, enabledDuring);
			}
			writer.WriteEndObject();
		}
		if (value.PrivateMode)
		{
			writer.WriteBoolean("PrivateMode", true);
		}
		if (value.Action != RuleAction.Open)
		{
			writer.WriteString("Action", value.Action.ToString());
		}
		if (value.Arguments != null)
		{
			writer.WriteString("Arguments", value.Arguments);
		}
		writer.WriteEndObject();
	}
}
