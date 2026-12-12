using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace MdTerm.Rendering.Ascii;

public sealed class TableRenderer : INodeRenderer
{
    public int Priority => 75;

    private readonly InlineMarkupRenderer _inline;

    public TableRenderer(InlineMarkupRenderer inline)
    {
        _inline = inline;
    }

    public bool CanRender(INode node)
        => node is IHtmlTableElement;

    public void Render(INode node)
    {
        var el = (IHtmlTableElement)node;

        // IHtmlTableElement.Rows covers thead/tbody/tfoot and bare <tr> children, but not nested tables.
        // Header: <thead>'s first row; otherwise a leading th-only row, if present.
        var headerRow = el.Head?.Rows is { Length: > 0 } headRows ? headRows[0] : null;
        if (headerRow == null && el.Rows is { Length: > 0 } rows && rows[0] is { } first
            && first.Cells.Length > 0 && first.Cells.All(c => c.TagName == "TH"))
        {
            headerRow = first;
        }

        var bodyRows = el.Rows.Where(r => r.ParentElement != el.Head && r != headerRow).ToList();

        var headerCells = headerRow?.Cells.ToList() ?? new List<IHtmlTableCellElement>();
        var columnCount = Math.Max(headerCells.Count, bodyRows.Select(r => r.Cells.Length).DefaultIfEmpty(0).Max());
        if (columnCount == 0)
            return;

        var table = new Table()
            .Border(TableBorder.Rounded)
            .BorderColor(Color.Grey);

        for (int i = 0; i < columnCount; i++)
        {
            var headerMarkup = i < headerCells.Count
                ? $"[bold white on grey19] {_inline.RenderChildren(headerCells[i])} [/]"
                : "";
            var column = new TableColumn(new Markup(headerMarkup));

            // Markdig emits pipe-table alignment as an inline style on every cell in the column.
            var alignSource = i < headerCells.Count
                ? headerCells[i]
                : bodyRows.Select(r => i < r.Cells.Length ? r.Cells[i] : null).FirstOrDefault(c => c != null);
            column.Alignment = ParseAlignment(alignSource);

            table.AddColumn(column);
        }

        if (headerRow == null)
            table.HideHeaders();

        foreach (var row in bodyRows)
        {
            var cells = new IRenderable[columnCount];
            for (int i = 0; i < columnCount; i++)
            {
                cells[i] = i < row.Cells.Length
                    ? new Markup(_inline.RenderChildren(row.Cells[i]).Trim())
                    : Text.Empty;
            }
            table.AddRow(cells);
        }

        AnsiConsole.Write(table);
        AnsiConsole.WriteLine();
    }

    private static Justify? ParseAlignment(IElement? cell)
    {
        var align = cell?.GetAttribute("align");
        var style = cell?.GetAttribute("style") ?? "";

        if (string.Equals(align, "right", StringComparison.OrdinalIgnoreCase) || style.Contains("text-align: right", StringComparison.OrdinalIgnoreCase))
            return Justify.Right;
        if (string.Equals(align, "center", StringComparison.OrdinalIgnoreCase) || style.Contains("text-align: center", StringComparison.OrdinalIgnoreCase))
            return Justify.Center;
        if (string.Equals(align, "left", StringComparison.OrdinalIgnoreCase) || style.Contains("text-align: left", StringComparison.OrdinalIgnoreCase))
            return Justify.Left;

        return null;
    }
}
