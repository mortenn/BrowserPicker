using System.Collections.Generic;
using System.Linq;

namespace BrowserPicker.Common;

/// <summary>
/// Applies the user's manual order to a browser's profiles. The stored profile list keeps discovery order.
/// </summary>
public static class BrowserProfileOrder
{
	/// <summary>
	/// Returns the profiles in manual order when <paramref name="sortBy"/> is manual, otherwise unchanged.
	/// Profiles without a position, such as newly discovered ones, come last in their existing order.
	/// </summary>
	public static IEnumerable<BrowserProfile> Apply(
		IEnumerable<BrowserProfile> profiles,
		SerializableSettings.SortOrder sortBy
	) => sortBy == SerializableSettings.SortOrder.Manual ? InManualOrder(profiles) : profiles;

	/// <summary>
	/// Whether <paramref name="profile"/> can move by <paramref name="offset"/> places (-1 is up, 1 is down).
	/// </summary>
	public static bool CanMove(IEnumerable<BrowserProfile> profiles, BrowserProfile profile, int offset)
	{
		var ordered = InManualOrder(profiles).ToList();
		var index = ordered.IndexOf(profile);
		return index >= 0 && index + offset >= 0 && index + offset < ordered.Count;
	}

	/// <summary>
	/// Moves <paramref name="profile"/> by <paramref name="offset"/> places and gives every profile a position.
	/// </summary>
	public static void Move(IEnumerable<BrowserProfile> profiles, BrowserProfile profile, int offset)
	{
		var ordered = InManualOrder(profiles).ToList();
		var index = ordered.IndexOf(profile);
		if (index < 0 || index + offset < 0 || index + offset >= ordered.Count)
		{
			return;
		}

		ordered.RemoveAt(index);
		ordered.Insert(index + offset, profile);
		for (var i = 0; i < ordered.Count; i++)
		{
			ordered[i].ManualOrder = i + 1;
		}
	}

	private static IEnumerable<BrowserProfile> InManualOrder(IEnumerable<BrowserProfile> profiles) =>
		profiles.OrderBy(p => p.ManualOrder > 0 ? p.ManualOrder : int.MaxValue);
}
