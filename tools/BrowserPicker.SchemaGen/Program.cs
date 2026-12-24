using System.Text.Json;
using BrowserPicker.Common;
using NJsonSchema;
using NJsonSchema.Generation;
using NJsonSchema.Generation.TypeMappers;

var outputPath =
	args.Length > 0
		? Path.GetFullPath(args[0])
		: Path.GetFullPath(
			Path.Combine(
				AppContext.BaseDirectory,
				"..",
				"..",
				"..",
				"..",
				"schemas",
				"browserpicker-settings.schema.json"
			)
		);

Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);

var generatorSettings = new SystemTextJsonSchemaGeneratorSettings
{
	SchemaType = SchemaType.JsonSchema,
	SerializerOptions = new JsonSerializerOptions(),
	// Without these, the schema asks for a number and for a time with a time zone, which the settings file doesn't use.
	TypeMappers =
	{
		new PrimitiveTypeMapper(
			typeof(DayOfWeek),
			schema =>
			{
				schema.Type = JsonObjectType.String;
				foreach (var day in Enum.GetNames<DayOfWeek>())
				{
					schema.Enumeration.Add(day);
				}
			}
		),
		new PrimitiveTypeMapper(
			typeof(TimeOnly),
			schema =>
			{
				schema.Type = JsonObjectType.String;
				schema.Pattern = "^([01]?[0-9]|2[0-3]):[0-5][0-9](:[0-5][0-9])?$";
			}
		),
	},
};

var schema = JsonSchema.FromType<SerializableSettings>(generatorSettings);
schema.Title = "Browser Picker settings";
schema.Description =
	"Settings document used by Browser Picker for backups, clipboard import/export, and persisted JSON settings.";
schema.Id = SerializableSettings.JsonSchemaUrl;
schema.AllowAdditionalProperties = true;

var schemaJson = schema.ToJson();
File.WriteAllText(outputPath, schemaJson + Environment.NewLine);

Console.WriteLine($"Wrote schema to {outputPath}");
