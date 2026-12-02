using MdTerm.Models;

namespace MdTerm.Cli;

public sealed class CommandLineParser
{
    public CliOptions Parse(string[] args)
    {
        bool showHelp = false;
        bool showVersion = false;
        bool listStyles = false;
        bool noPager = false;
        RenderMode mode = RenderMode.Ascii;
        ImageMode images = ImageMode.Auto;
        string? filePath = null;
        var errors = new List<string>();

        for (int i = 0; i < args.Length; i++)
        {
            var arg = args[i];

            if (arg == "--help" || arg == "-h")
                showHelp = true;
            else if (arg == "--version" || arg == "-v")
                showVersion = true;
            else if (arg == "--list-styles")
                listStyles = true;
            else if (arg == "--no-pager")
                noPager = true;
            else if (arg == "--mode")
            {
                if (i + 1 < args.Length)
                    mode = ParseMode(args[++i], errors);
                else
                    errors.Add("Option '--mode' requires a value.");
            }
            else if (arg.StartsWith("--mode=", StringComparison.Ordinal))
                mode = ParseMode(arg.Substring("--mode=".Length), errors);
            else if (arg == "--images")
            {
                if (i + 1 < args.Length)
                    images = ParseImageMode(args[++i], errors);
                else
                    errors.Add("Option '--images' requires a value.");
            }
            else if (arg.StartsWith("--images=", StringComparison.Ordinal))
                images = ParseImageMode(arg.Substring("--images=".Length), errors);
            else if (arg.StartsWith('-'))
                errors.Add($"Unknown option: {arg}");
            else if (filePath != null)
                errors.Add($"Only one file can be rendered at a time (got '{filePath}' and '{arg}').");
            else
                filePath = arg;
        }

        return new CliOptions
        {
            ShowHelp = showHelp,
            ShowVersion = showVersion,
            ListStyles = listStyles,
            NoPager = noPager,
            Mode = mode,
            Images = images,
            FilePath = filePath,
            Errors = errors
        };
    }

    private static RenderMode ParseMode(string value, List<string> errors)
    {
        if (Enum.TryParse<RenderMode>(value, ignoreCase: true, out var mode) && Enum.IsDefined(mode))
            return mode;

        errors.Add($"Unknown mode: {value}");
        return RenderMode.Ascii;
    }

    private static ImageMode ParseImageMode(string value, List<string> errors)
    {
        if (Enum.TryParse<ImageMode>(value, ignoreCase: true, out var images) && Enum.IsDefined(images))
            return images;

        errors.Add($"Unknown images value: {value} (expected auto, on or off)");
        return ImageMode.Auto;
    }
}
