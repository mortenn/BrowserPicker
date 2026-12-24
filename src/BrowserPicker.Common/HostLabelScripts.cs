using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace BrowserPicker.Common;

/// <summary>
/// Finds host labels that mix writing systems, such as Latin letters with Cyrillic look-alikes.
/// </summary>
internal static class HostLabelScripts
{
	private enum Script
	{
		Latin,
		Greek,
		Coptic,
		Cyrillic,
		Armenian,
		Hebrew,
		Arabic,
		Syriac,
		Thaana,
		NKo,
		Devanagari,
		Bengali,
		Gurmukhi,
		Gujarati,
		Oriya,
		Tamil,
		Telugu,
		Kannada,
		Malayalam,
		Sinhala,
		Thai,
		Lao,
		Tibetan,
		Myanmar,
		Georgian,
		Ethiopic,
		Cherokee,
		CanadianAboriginal,
		Khmer,
		Mongolian,
		Tifinagh,
		Lisu,
		Yi,
		Hangul,
		Hiragana,
		Katakana,
		Bopomofo,
		Han,
	}

	/// <summary>
	/// Scripts normally written together, taken from the "Highly Restrictive" level of Unicode Technical Standard #39:
	/// Japanese, Chinese with Bopomofo, and Korean, each with Latin.
	/// </summary>
	private static readonly Script[][] UsualMixes =
	[
		[Script.Latin, Script.Han, Script.Hiragana, Script.Katakana],
		[Script.Latin, Script.Han, Script.Bopomofo],
		[Script.Latin, Script.Han, Script.Hangul],
	];

	/// <summary>
	/// Letters and marks allowed in host names, in code point order. Characters outside these ranges are neutral:
	/// digits, hyphens, combining accents and other characters shared between scripts, and rare or historic scripts.
	/// </summary>
	private static readonly (int First, int Last, Script Script)[] Ranges =
	[
		('A', 'Z', Script.Latin),
		('a', 'z', Script.Latin),
		(0x00DF, 0x00F6, Script.Latin),
		(0x00F8, 0x02AF, Script.Latin),
		(0x0370, 0x03E1, Script.Greek),
		(0x03E2, 0x03EF, Script.Coptic),
		(0x03F0, 0x03FF, Script.Greek),
		(0x0400, 0x0484, Script.Cyrillic),
		(0x0487, 0x052F, Script.Cyrillic),
		(0x0531, 0x0588, Script.Armenian),
		(0x0591, 0x05F4, Script.Hebrew),
		(0x0610, 0x061A, Script.Arabic),
		(0x0620, 0x063F, Script.Arabic),
		(0x0641, 0x064A, Script.Arabic),
		(0x0656, 0x065F, Script.Arabic),
		(0x066E, 0x066F, Script.Arabic),
		(0x0671, 0x06FF, Script.Arabic),
		(0x0710, 0x074F, Script.Syriac),
		(0x0750, 0x077F, Script.Arabic),
		(0x0780, 0x07B1, Script.Thaana),
		(0x07C0, 0x07FD, Script.NKo),
		(0x0860, 0x086A, Script.Syriac),
		(0x0870, 0x08E1, Script.Arabic),
		(0x08E3, 0x08FF, Script.Arabic),
		(0x0900, 0x0950, Script.Devanagari),
		(0x0955, 0x0963, Script.Devanagari),
		(0x0966, 0x097F, Script.Devanagari),
		(0x0980, 0x09FE, Script.Bengali),
		(0x0A01, 0x0A75, Script.Gurmukhi),
		(0x0A81, 0x0AFF, Script.Gujarati),
		(0x0B01, 0x0B71, Script.Oriya),
		(0x0B82, 0x0BEF, Script.Tamil),
		(0x0C00, 0x0C7F, Script.Telugu),
		(0x0C80, 0x0CF3, Script.Kannada),
		(0x0D00, 0x0D7F, Script.Malayalam),
		(0x0D81, 0x0DF3, Script.Sinhala),
		(0x0E01, 0x0E59, Script.Thai),
		(0x0E81, 0x0EDF, Script.Lao),
		(0x0F00, 0x0FC6, Script.Tibetan),
		(0x1000, 0x109D, Script.Myanmar),
		(0x10D0, 0x10FF, Script.Georgian),
		(0x1100, 0x11FF, Script.Hangul),
		(0x1200, 0x139F, Script.Ethiopic),
		(0x13A0, 0x13FF, Script.Cherokee),
		(0x1401, 0x167F, Script.CanadianAboriginal),
		(0x1780, 0x17E9, Script.Khmer),
		(0x180B, 0x18AA, Script.Mongolian),
		(0x18B0, 0x18F5, Script.CanadianAboriginal),
		(0x1D00, 0x1D25, Script.Latin),
		(0x1D26, 0x1D2A, Script.Greek),
		(0x1D2B, 0x1D2B, Script.Cyrillic),
		(0x1D2C, 0x1D9A, Script.Latin),
		(0x1E00, 0x1EFF, Script.Latin),
		(0x1F00, 0x1FFF, Script.Greek),
		(0x2C60, 0x2C7F, Script.Latin),
		(0x2C80, 0x2CF3, Script.Coptic),
		(0x2D00, 0x2D2D, Script.Georgian),
		(0x2D30, 0x2D7F, Script.Tifinagh),
		(0x2D80, 0x2DDE, Script.Ethiopic),
		(0x2DE0, 0x2DFF, Script.Cyrillic),
		(0x3005, 0x3007, Script.Han),
		(0x3041, 0x3096, Script.Hiragana),
		(0x309D, 0x309F, Script.Hiragana),
		(0x30A1, 0x30FA, Script.Katakana),
		(0x30FD, 0x30FF, Script.Katakana),
		(0x3105, 0x312F, Script.Bopomofo),
		(0x31A0, 0x31BF, Script.Bopomofo),
		(0x31F0, 0x31FF, Script.Katakana),
		(0x3400, 0x4DBF, Script.Han),
		(0x4E00, 0x9FFF, Script.Han),
		(0xA000, 0xA48C, Script.Yi),
		(0xA4D0, 0xA4FD, Script.Lisu),
		(0xA640, 0xA69F, Script.Cyrillic),
		(0xA722, 0xA787, Script.Latin),
		(0xA78B, 0xA7FF, Script.Latin),
		(0xA8E0, 0xA8FF, Script.Devanagari),
		(0xA960, 0xA97C, Script.Hangul),
		(0xA9E0, 0xA9FE, Script.Myanmar),
		(0xAA60, 0xAA7F, Script.Myanmar),
		(0xAB01, 0xAB2E, Script.Ethiopic),
		(0xAB30, 0xAB64, Script.Latin),
		(0xAB66, 0xAB69, Script.Latin),
		(0xAB70, 0xABBF, Script.Cherokee),
		(0xAC00, 0xD7FB, Script.Hangul),
		(0xFA0E, 0xFA29, Script.Han),
		(0x20000, 0x323AF, Script.Han),
	];

	/// <summary>
	/// True when the label combines scripts that are not normally written together.
	/// </summary>
	/// <param name="label">One label of a host name, in Unicode rather than punycode.</param>
	internal static bool IsMixed(string label)
	{
		var scripts = new HashSet<Script>();
		foreach (var rune in label.EnumerateRunes())
		{
			if (GetScript(rune) is { } script)
			{
				scripts.Add(script);
			}
		}

		return scripts.Count > 1 && !UsualMixes.Any(scripts.IsSubsetOf);
	}

	private static Script? GetScript(Rune rune)
	{
		foreach (var (first, last, script) in Ranges)
		{
			if (rune.Value < first)
			{
				return null;
			}

			if (rune.Value <= last)
			{
				return script;
			}
		}

		return null;
	}
}
