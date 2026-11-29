using System.Collections.Generic;
using BrowserPicker.Common;
using BrowserPicker.Common.Resources;

namespace BrowserPicker.UI.ViewModels;

public sealed record RuleActionOption(string Label, RuleAction Action)
{
	public override string ToString() => Label;
}

public static class RuleActionOptions
{
	public static IReadOnlyList<RuleActionOption> All { get; } =
	[
		new(Strings.RuleAction_Open, RuleAction.Open),
		new(Strings.RuleAction_ShowPicker, RuleAction.ShowPicker),
		new(Strings.RuleAction_DoNothing, RuleAction.DoNothing),
	];
}
