using MdTerm.Rendering.Ascii;

namespace MdTerm.Tests;

public sealed class MathTests
{
    [Theory]
    [InlineData(@"\alpha + \beta", "α + β")]
    [InlineData(@"\Gamma \Delta \Omega", "Γ Δ Ω")]
    [InlineData(@"a \times b \cdot c", "a × b ⋅ c")]
    [InlineData(@"x \leq y \geq z \neq w \approx v", "x ≤ y ≥ z ≠ w ≈ v")]
    [InlineData(@"\pm \infty", "± ∞")]
    [InlineData(@"f: A \to B", "f: A → B")]
    [InlineData(@"\forall x \in A, \exists y", "∀ x ∈ A, ∃ y")]
    [InlineData(@"\sum \prod \int", "∑ ∏ ∫")]
    [InlineData("x^2", "x²")]
    [InlineData("x^{10}", "x¹⁰")]
    [InlineData("e^{-1}", "e⁻¹")]
    [InlineData("a_i", "aᵢ")]
    [InlineData("x_{n+1}", "xₙ₊₁")]
    [InlineData(@"\sum_{i=1}^{n} i", "∑ᵢ₌₁ⁿ i")]
    [InlineData(@"\frac{a}{b}", "a/b")]
    [InlineData(@"\frac{a+b}{2}", "(a+b)/2")]
    [InlineData(@"\sqrt{2}", "√2")]
    [InlineData(@"\sqrt{x+1}", "√(x+1)")]
    [InlineData(@"\mathbb{R}", "ℝ")]
    [InlineData(@"\mathbb{N} \subseteq \mathbb{Z}", "ℕ ⊆ ℤ")]
    [InlineData(@"\sin x + \cos y", "sin x + cos y")]
    [InlineData(@"\text{if } x", "if x")]
    [InlineData(@"\{ a, b \}", "{ a, b }")]
    [InlineData(@"\left( x \right)", "( x )")]
    [InlineData("f'(x)", "f′(x)")]
    [InlineData(@"90^\circ", "90°")]
    [InlineData("a   +\n b", "a + b")]
    public void Converts(string latex, string expected)
        => Assert.Equal(expected, LatexToUnicode.TryConvert(latex));

    [Theory]
    [InlineData(@"\begin{matrix} a & b \end{matrix}")] // environments
    [InlineData(@"\unknowncommand")]
    [InlineData("x^q")]                                // no superscript q in Unicode
    [InlineData("x_{y}")]                              // no subscript y
    [InlineData(@"\frac{a}")]                          // missing argument
    [InlineData("{a")]                                 // unbalanced
    [InlineData("a}")]
    [InlineData(@"\sqrt[5]{x}")]                       // no fifth-root sign
    public void Unconvertible_ReturnsNull(string latex)
        => Assert.Null(LatexToUnicode.TryConvert(latex));

    [Fact]
    public async Task InlineMath_RendersAsUnicode()
    {
        var output = await RenderHelper.RenderAsync(@"Let $\alpha + \beta = \gamma$ hold.");

        Assert.Contains("Let α + β = γ hold.", output);
        Assert.DoesNotContain(@"\alpha", output);
        Assert.DoesNotContain(@"\(", output);
    }

    [Fact]
    public async Task DollarAmounts_AreNotMath()
    {
        var output = await RenderHelper.RenderAsync("It costs $5 and $10 today.");

        Assert.Contains("It costs $5 and $10 today.", output);
    }

    [Fact]
    public async Task DisplayMath_RendersAsIndentedBlock()
    {
        var output = await RenderHelper.RenderAsync("Before\n\n$$\n\\sum_{i=1}^{n} i\n$$\n\nAfter");

        var lines = RenderHelper.Lines(output);
        Assert.Contains("    ∑ᵢ₌₁ⁿ i", lines);
        Assert.DoesNotContain(@"\[", output);
    }

    [Fact]
    public async Task DisplayMath_LineBreaksStartNewLines()
    {
        var output = await RenderHelper.RenderAsync("$$\na = 1 \\\\\nb = 2\n$$");

        var lines = RenderHelper.Lines(output);
        Assert.Contains("    a = 1", lines);
        Assert.Contains("    b = 2", lines);
    }

    [Fact]
    public async Task InlineMath_Unconvertible_ShowsSourceWithDelimiters()
    {
        var output = await RenderHelper.RenderAsync(@"See $\unknown{x}$ here.");

        Assert.Contains(@"See $\unknown{x}$ here.", output);
    }

    [Fact]
    public async Task InlineMath_Fallback_IsStyledDifferentlyFromConverted()
    {
        var converted = await RenderHelper.RenderAsync(@"$\alpha$", ansi: true);
        var fallback = await RenderHelper.RenderAsync(@"$\unknown$", ansi: true);

        Assert.Equal("\u001b[3m", StyleBefore(converted, "α"));
        Assert.Equal("\u001b[38;5;8m", StyleBefore(fallback, "$\\unknown$"));
    }

    [Fact]
    public async Task DisplayMath_Unconvertible_ShowsSource()
    {
        var output = await RenderHelper.RenderAsync("$$\n\\begin{matrix} a & b \\end{matrix}\n$$");

        Assert.Contains(@"    \begin{matrix} a & b \end{matrix}", RenderHelper.Lines(output));
    }

    [Fact]
    public async Task Math_WithMarkupBrackets_RendersLiterally()
    {
        var output = await RenderHelper.RenderAsync(@"$[a, b] \cup [c]$ and $[\unknown]$");

        Assert.Contains("[a, b] ∪ [c]", output);
        Assert.Contains(@"$[\unknown]$", output);
    }

    [Fact]
    public async Task Math_ControlCharacters_AreSanitized()
    {
        var output = await RenderHelper.RenderAsync("$a\u001b]52;c;eA==\u0007b$\n\n$$\nx\u001b[2J\n$$");

        Assert.DoesNotContain('\u001b', output);
        Assert.DoesNotContain('\u0007', output);
    }

    [Fact]
    public async Task DisplayMath_InBlockquote_RendersUnicode()
    {
        var output = await RenderHelper.RenderAsync("> $$\n> \\alpha^2\n> $$");

        Assert.Contains("α²", output);
        Assert.DoesNotContain(@"\[", output);
    }

    [Fact]
    public async Task InlineMath_InListItem_RendersUnicode()
    {
        var output = await RenderHelper.RenderAsync(@"- $x \leq y$");

        Assert.Contains("x ≤ y", output);
    }

    [Fact]
    public async Task DisplayMath_InListItem_RendersUnicode()
    {
        var output = await RenderHelper.RenderAsync("- item\n\n  $$\n  x \\geq 0\n  $$");

        Assert.Contains("x ≥ 0", output);
        Assert.DoesNotContain(@"\[", output);
    }

    /// <summary>The last SGR sequence emitted before <paramref name="text"/>.</summary>
    private static string StyleBefore(string output, string text)
    {
        var at = output.IndexOf(text, StringComparison.Ordinal);
        Assert.True(at >= 0, $"'{text}' not in output");
        var esc = output.LastIndexOf('\u001b', at);
        return output[esc..at];
    }
}
