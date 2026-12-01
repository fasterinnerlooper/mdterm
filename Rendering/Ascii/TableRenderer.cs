using AngleSharp.Dom;
using Spectre.Console;

namespace MdTerm.Rendering.Ascii;

public sealed class TableRenderer : INodeRenderer
{
    public int Priority => 75;

    public bool CanRender(INode node)
        => node is IElement el && el.TagName == "TABLE";

    public void Render(INode node)
    {
        var el = (IElement)node;
        var allRows = el.QuerySelectorAll("tr").ToList();

        // Header: <thead>'s first row; otherwise a leading th-only row, if present.
        var headerRow = el.QuerySelector("thead tr")
            ?? allRows.Take(1).FirstOrDefault(r =>Cells(r).Any() && Cells(r).All(c => c.TagName == "TH"));
        var headers = headerRow == null
            ? new List<string>()
            : Cells(headerRow).Select(c => c.TextContent.EscapeMarkup()).ToList();

        var bodyRows = allRows
            .Where(r => r.Children.Any(c => c.TagName == "TD"))
            .Select(r => Cells(r).Select(c => c.TextContent.EscapeMarkup()).ToList())
            .ToList();

        var columnCount = Math.Max(headers.Count, bodyRows.Select(r => r.Count).DefaultIfEmpty(0).Max());
        if (columnCount == 0)
            return;

        var table = new Table()
            .Border(TableBorder.Rounded)
            .BorderColor(Color.Grey);

        for (int i = 0; i < columnCount; i++)
        {
            var header = i < headers.Count ? headers[i] : "";
            table.AddColumn(new TableColumn(new Markup($"[bold white on grey19] {header} [/]")));
        }

        if (headerRow == null)
            table.HideHeaders();

        foreach (var row in bodyRows)
        {
            while (row.Count < columnCount)
                row.Add("");
            table.AddRow(row.ToArray());
        }

        AnsiConsole.Write(table);
        AnsiConsole.WriteLine();
    }

    private static IEnumerable<IElement> Cells(IElement row)
        => row.Children.Where(c => c.TagName == "TD" || c.TagName == "TH");
}
