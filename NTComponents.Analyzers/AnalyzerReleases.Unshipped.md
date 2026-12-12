; Unshipped analyzer release
; https://github.com/dotnet/roslyn-analyzers/blob/main/src/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
NTC1114 | Usage | Warning | NTListView and NTGridView require either Items or ItemsProvider, not both.
NTC1115 | Usage | Warning | NTListView does not support using Virtualize and ShowPagination together.
NTC1116 | Accessibility | Info | A selectable NTListView or NTGridView needs an AriaLabel that describes the selection.
NTC1117 | Accessibility | Warning | NTListItemContent and NTGridItemContent need a non-empty Headline.
NTC1118 | Usage | Warning | Item content shows one element per slot.
NTC1119 | Usage | Warning | A selectable view uses the trailing slot for its selection control.
NTC1120 | Usage | Warning | NTGridItemContent shows one media element.
