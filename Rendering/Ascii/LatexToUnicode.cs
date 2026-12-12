using System.Text;

namespace MdTerm.Rendering.Ascii;

/// <summary>
/// Converts a subset of LaTeX math to plain Unicode text: Greek letters, common operators and
/// relations, \frac, \sqrt, \mathbb and super/subscripts that Unicode has glyphs for.
/// All or nothing: anything outside the subset makes <see cref="TryConvert"/> return null, so the
/// caller shows the source instead of a half-converted expression.
/// </summary>
public static class LatexToUnicode
{
    /// <returns>The Unicode text, with <c>\\</c> line breaks as '\n'; null when any part is unsupported.</returns>
    public static string? TryConvert(string latex)
    {
        try
        {
            var raw = new Parser(latex).ParseTopLevel();
            var lines = raw.Split('\n')
                .Select(CollapseSpaces)
                .Where(l => l.Length > 0);
            return string.Join('\n', lines);
        }
        catch (UnsupportedException)
        {
            return null;
        }
    }

    private static string CollapseSpaces(string line)
    {
        var sb = new StringBuilder(line.Length);
        foreach (var c in line)
        {
            if (c == ' ' && (sb.Length == 0 || sb[^1] == ' '))
                continue;
            sb.Append(c);
        }
        return sb.ToString().TrimEnd();
    }

    private sealed class UnsupportedException : Exception;

    private sealed class Parser(string source)
    {
        private int _pos;

        public string ParseTopLevel() => ParseSequence(inGroup: false);

        private bool AtEnd => _pos >= source.Length;
        private char Peek => source[_pos];

        private string ParseSequence(bool inGroup)
        {
            var sb = new StringBuilder();
            while (!AtEnd)
            {
                var c = Peek;
                if (c == '}')
                {
                    if (!inGroup)
                        throw new UnsupportedException();
                    _pos++;
                    return sb.ToString();
                }

                if (char.IsWhiteSpace(c))
                {
                    _pos++;
                    sb.Append(' ');
                    continue;
                }

                // A script with no base, e.g. {}^2 or a leading ^.
                var atom = c is '^' or '_' ? "" : ParseAtom();
                sb.Append(atom).Append(ParseScripts());
            }

            if (inGroup)
                throw new UnsupportedException();
            return sb.ToString();
        }

        private string ParseScripts()
        {
            var sb = new StringBuilder();
            while (!AtEnd && Peek is '^' or '_')
            {
                var table = Peek == '^' ? Superscripts : Subscripts;
                _pos++;
                var arg = ParseArgument();
                if (table == Superscripts && arg == "∘")
                {
                    sb.Append('°');
                    continue;
                }
                foreach (var ch in arg)
                {
                    if (ch == ' ')
                        continue;
                    if (!table.TryGetValue(ch, out var mapped))
                        throw new UnsupportedException();
                    sb.Append(mapped);
                }
            }
            return sb.ToString();
        }

        /// <summary>A command or script argument: a {group}, a \command or a single character.</summary>
        private string ParseArgument()
        {
            SkipWhitespace();
            if (AtEnd || Peek is '}' or '^' or '_')
                throw new UnsupportedException();
            return ParseAtom();
        }

        private string ParseAtom()
        {
            var c = Peek;
            _pos++;
            return c switch
            {
                '{' => ParseSequence(inGroup: true),
                '\\' => ParseCommand(),
                '\'' => "′",
                '~' => " ",
                // Alignment and macro parameters only make sense inside environments and definitions.
                '&' or '#' => throw new UnsupportedException(),
                _ => c.ToString()
            };
        }

        private string ParseCommand()
        {
            if (AtEnd)
                throw new UnsupportedException();

            var start = _pos;
            while (!AtEnd && char.IsAsciiLetter(Peek))
                _pos++;

            if (_pos == start)
            {
                // Control symbol: a backslash and one non-letter.
                var symbol = Peek;
                _pos++;
                return symbol switch
                {
                    '\\' => "\n",
                    ',' or ':' or ';' or '>' or ' ' => " ",
                    '!' => "",
                    '{' or '}' or '%' or '$' or '&' or '#' or '_' => symbol.ToString(),
                    '|' => "‖",
                    _ => throw new UnsupportedException()
                };
            }

            var name = source[start.._pos];

            if (Symbols.TryGetValue(name, out var mapped))
                return mapped;
            if (Functions.Contains(name))
                return name;
            if (Accents.TryGetValue(name, out var accent))
            {
                var arg = ParseArgument();
                if (arg.Length != 1)
                    throw new UnsupportedException();
                return arg + accent;
            }

            switch (name)
            {
                case "frac" or "dfrac" or "tfrac":
                    var numerator = ParseArgument();
                    var denominator = ParseArgument();
                    return Wrap(numerator) + "/" + Wrap(denominator);
                case "sqrt":
                    return ParseRoot();
                case "mathbb":
                    return string.Concat(ParseArgument().Select(DoubleStruck));
                case "mathrm" or "mathit" or "mathbf" or "mathsf" or "mathtt" or "boldsymbol" or "operatorname":
                    return ParseArgument();
                case "text" or "textrm" or "textit" or "textbf" or "mbox":
                    return ReadRawGroup();
                case "left" or "right" or "big" or "Big" or "bigg" or "Bigg"
                    or "bigl" or "bigr" or "Bigl" or "Bigr" or "biggl" or "biggr" or "Biggl" or "Biggr":
                    // Sizing only: the delimiter that follows renders as itself; '.' means none.
                    SkipWhitespace();
                    if (!AtEnd && Peek == '.')
                        _pos++;
                    return "";
                default:
                    throw new UnsupportedException();
            }
        }

        private string ParseRoot()
        {
            var sign = "√";
            SkipWhitespace();
            if (!AtEnd && Peek == '[')
            {
                var close = source.IndexOf(']', _pos);
                if (close < 0)
                    throw new UnsupportedException();
                var index = source[(_pos + 1)..close].Trim();
                _pos = close + 1;
                sign = index switch
                {
                    "2" => "√",
                    "3" => "∛",
                    "4" => "∜",
                    _ => throw new UnsupportedException()
                };
            }
            return sign + Wrap(ParseArgument());
        }

        /// <summary>The verbatim contents of a {group}, for \text: spaces there are significant.</summary>
        private string ReadRawGroup()
        {
            SkipWhitespace();
            if (AtEnd || Peek != '{')
                throw new UnsupportedException();

            var depth = 0;
            var start = _pos + 1;
            for (; !AtEnd; _pos++)
            {
                if (Peek == '{')
                    depth++;
                else if (Peek == '}' && --depth == 0)
                {
                    var text = source[start.._pos];
                    _pos++;
                    // Commands inside \text would need their own text-mode table; show the source instead.
                    if (text.IndexOfAny(['\\', '{', '}']) >= 0)
                        throw new UnsupportedException();
                    return text;
                }
            }
            throw new UnsupportedException();
        }

        private void SkipWhitespace()
        {
            while (!AtEnd && char.IsWhiteSpace(Peek))
                _pos++;
        }
    }

    /// <summary>Parenthesises a fraction or root operand unless it is a single term (letters, digits, scripts).</summary>
    private static string Wrap(string operand)
    {
        var trimmed = operand.Trim();
        if (trimmed.Length == 0)
            throw new UnsupportedException();
        return trimmed.All(c => char.IsLetterOrDigit(c) || char.IsNumber(c) || c is '.' or '′' || char.IsSurrogate(c))
            ? trimmed
            : "(" + trimmed + ")";
    }

    private static string DoubleStruck(char c) => c switch
    {
        'C' => "ℂ",
        'H' => "ℍ",
        'N' => "ℕ",
        'P' => "ℙ",
        'Q' => "ℚ",
        'R' => "ℝ",
        'Z' => "ℤ",
        >= 'A' and <= 'Z' => char.ConvertFromUtf32(0x1D538 + (c - 'A')),
        >= 'a' and <= 'z' => char.ConvertFromUtf32(0x1D552 + (c - 'a')),
        >= '0' and <= '9' => char.ConvertFromUtf32(0x1D7D8 + (c - '0')),
        ' ' => "",
        _ => throw new UnsupportedException()
    };

    private static readonly Dictionary<string, string> Symbols = new()
    {
        // Greek, lower case. LaTeX's \epsilon and \phi are the lunate/closed forms; the var- forms are the common ones.
        ["alpha"] = "α", ["beta"] = "β", ["gamma"] = "γ", ["delta"] = "δ", ["epsilon"] = "ϵ", ["varepsilon"] = "ε",
        ["zeta"] = "ζ", ["eta"] = "η", ["theta"] = "θ", ["vartheta"] = "ϑ", ["iota"] = "ι", ["kappa"] = "κ",
        ["lambda"] = "λ", ["mu"] = "μ", ["nu"] = "ν", ["xi"] = "ξ", ["omicron"] = "ο", ["pi"] = "π", ["varpi"] = "ϖ",
        ["rho"] = "ρ", ["varrho"] = "ϱ", ["sigma"] = "σ", ["varsigma"] = "ς", ["tau"] = "τ", ["upsilon"] = "υ",
        ["phi"] = "ϕ", ["varphi"] = "φ", ["chi"] = "χ", ["psi"] = "ψ", ["omega"] = "ω",
        // Greek, upper case (those LaTeX defines; the rest look like Latin capitals).
        ["Gamma"] = "Γ", ["Delta"] = "Δ", ["Theta"] = "Θ", ["Lambda"] = "Λ", ["Xi"] = "Ξ", ["Pi"] = "Π",
        ["Sigma"] = "Σ", ["Upsilon"] = "Υ", ["Phi"] = "Φ", ["Psi"] = "Ψ", ["Omega"] = "Ω",
        // Binary operators.
        ["times"] = "×", ["cdot"] = "⋅", ["div"] = "÷", ["pm"] = "±", ["mp"] = "∓", ["ast"] = "∗", ["star"] = "⋆",
        ["circ"] = "∘", ["bullet"] = "∙", ["oplus"] = "⊕", ["otimes"] = "⊗", ["cup"] = "∪", ["cap"] = "∩",
        ["setminus"] = "∖", ["wedge"] = "∧", ["land"] = "∧", ["vee"] = "∨", ["lor"] = "∨",
        // Relations.
        ["leq"] = "≤", ["le"] = "≤", ["geq"] = "≥", ["ge"] = "≥", ["neq"] = "≠", ["ne"] = "≠", ["approx"] = "≈",
        ["equiv"] = "≡", ["sim"] = "∼", ["simeq"] = "≃", ["cong"] = "≅", ["propto"] = "∝", ["ll"] = "≪", ["gg"] = "≫",
        ["in"] = "∈", ["notin"] = "∉", ["ni"] = "∋", ["subset"] = "⊂", ["subseteq"] = "⊆", ["supset"] = "⊃",
        ["supseteq"] = "⊇", ["perp"] = "⊥", ["parallel"] = "∥", ["mid"] = "∣",
        // Arrows.
        ["to"] = "→", ["rightarrow"] = "→", ["leftarrow"] = "←", ["gets"] = "←", ["leftrightarrow"] = "↔",
        ["Rightarrow"] = "⇒", ["Leftarrow"] = "⇐", ["Leftrightarrow"] = "⇔", ["implies"] = "⟹", ["iff"] = "⟺",
        ["mapsto"] = "↦", ["uparrow"] = "↑", ["downarrow"] = "↓",
        // Big operators and other symbols.
        ["sum"] = "∑", ["prod"] = "∏", ["coprod"] = "∐", ["int"] = "∫", ["iint"] = "∬", ["iiint"] = "∭", ["oint"] = "∮",
        ["bigcup"] = "⋃", ["bigcap"] = "⋂", ["infty"] = "∞", ["partial"] = "∂", ["nabla"] = "∇",
        ["forall"] = "∀", ["exists"] = "∃", ["nexists"] = "∄", ["neg"] = "¬", ["lnot"] = "¬",
        ["emptyset"] = "∅", ["varnothing"] = "∅", ["angle"] = "∠", ["prime"] = "′", ["hbar"] = "ℏ", ["ell"] = "ℓ",
        ["Re"] = "ℜ", ["Im"] = "ℑ", ["aleph"] = "ℵ", ["degree"] = "°",
        ["cdots"] = "⋯", ["ldots"] = "…", ["dots"] = "…", ["vdots"] = "⋮", ["ddots"] = "⋱",
        // Delimiters.
        ["langle"] = "⟨", ["rangle"] = "⟩", ["lceil"] = "⌈", ["rceil"] = "⌉", ["lfloor"] = "⌊", ["rfloor"] = "⌋",
        ["lbrace"] = "{", ["rbrace"] = "}", ["vert"] = "|", ["Vert"] = "‖",
        // Spacing.
        ["quad"] = " ", ["qquad"] = " ",
    };

    /// <summary>Upright operator names, printed as their own name.</summary>
    private static readonly HashSet<string> Functions =
    [
        "sin", "cos", "tan", "sec", "csc", "cot", "arcsin", "arccos", "arctan", "sinh", "cosh", "tanh",
        "log", "ln", "lg", "exp", "lim", "liminf", "limsup", "max", "min", "sup", "inf", "det", "dim",
        "ker", "deg", "gcd", "arg", "Pr", "mod", "bmod",
    ];

    /// <summary>Combining marks, applied to single-character arguments only.</summary>
    private static readonly Dictionary<string, string> Accents = new()
    {
        ["hat"] = "̂", ["bar"] = "̄", ["overline"] = "̅", ["tilde"] = "̃",
        ["vec"] = "⃗", ["dot"] = "̇", ["ddot"] = "̈",
    };

    private static readonly Dictionary<char, char> Superscripts = new()
    {
        ['0'] = '⁰', ['1'] = '¹', ['2'] = '²', ['3'] = '³', ['4'] = '⁴',
        ['5'] = '⁵', ['6'] = '⁶', ['7'] = '⁷', ['8'] = '⁸', ['9'] = '⁹',
        ['+'] = '⁺', ['-'] = '⁻', ['−'] = '⁻', ['='] = '⁼', ['('] = '⁽', [')'] = '⁾',
        ['a'] = 'ᵃ', ['b'] = 'ᵇ', ['c'] = 'ᶜ', ['d'] = 'ᵈ', ['e'] = 'ᵉ', ['f'] = 'ᶠ', ['g'] = 'ᵍ', ['h'] = 'ʰ',
        ['i'] = 'ⁱ', ['j'] = 'ʲ', ['k'] = 'ᵏ', ['l'] = 'ˡ', ['m'] = 'ᵐ', ['n'] = 'ⁿ', ['o'] = 'ᵒ', ['p'] = 'ᵖ',
        ['r'] = 'ʳ', ['s'] = 'ˢ', ['t'] = 'ᵗ', ['u'] = 'ᵘ', ['v'] = 'ᵛ', ['w'] = 'ʷ', ['x'] = 'ˣ', ['y'] = 'ʸ',
        ['z'] = 'ᶻ',
        ['A'] = 'ᴬ', ['B'] = 'ᴮ', ['D'] = 'ᴰ', ['E'] = 'ᴱ', ['G'] = 'ᴳ', ['H'] = 'ᴴ', ['I'] = 'ᴵ', ['J'] = 'ᴶ',
        ['K'] = 'ᴷ', ['L'] = 'ᴸ', ['M'] = 'ᴹ', ['N'] = 'ᴺ', ['O'] = 'ᴼ', ['P'] = 'ᴾ', ['R'] = 'ᴿ', ['T'] = 'ᵀ',
        ['U'] = 'ᵁ', ['V'] = 'ⱽ', ['W'] = 'ᵂ',
        ['α'] = 'ᵅ', ['β'] = 'ᵝ', ['γ'] = 'ᵞ', ['δ'] = 'ᵟ', ['θ'] = 'ᶿ', ['φ'] = 'ᵠ', ['ϕ'] = 'ᵠ', ['χ'] = 'ᵡ',
        ['′'] = '′',
    };

    private static readonly Dictionary<char, char> Subscripts = new()
    {
        ['0'] = '₀', ['1'] = '₁', ['2'] = '₂', ['3'] = '₃', ['4'] = '₄',
        ['5'] = '₅', ['6'] = '₆', ['7'] = '₇', ['8'] = '₈', ['9'] = '₉',
        ['+'] = '₊', ['-'] = '₋', ['−'] = '₋', ['='] = '₌', ['('] = '₍', [')'] = '₎',
        ['a'] = 'ₐ', ['e'] = 'ₑ', ['h'] = 'ₕ', ['i'] = 'ᵢ', ['j'] = 'ⱼ', ['k'] = 'ₖ', ['l'] = 'ₗ', ['m'] = 'ₘ',
        ['n'] = 'ₙ', ['o'] = 'ₒ', ['p'] = 'ₚ', ['r'] = 'ᵣ', ['s'] = 'ₛ', ['t'] = 'ₜ', ['u'] = 'ᵤ', ['v'] = 'ᵥ',
        ['x'] = 'ₓ',
        ['β'] = 'ᵦ', ['γ'] = 'ᵧ', ['ρ'] = 'ᵨ', ['φ'] = 'ᵩ', ['ϕ'] = 'ᵩ', ['χ'] = 'ᵪ',
    };
}
