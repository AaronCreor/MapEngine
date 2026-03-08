using System.Text;
using System.Xml.Linq;

namespace MapEngine.Core.Services;

internal static class RegionIdentityResolver
{
    public static RegionIdentity Resolve(XElement element)
    {
        var id = GetAttributeValue(element, "id");
        var name = GetAttributeValue(element, "name");
        var className = GetAttributeValue(element, "class");

        string? isoCode = null;
        string key;

        if (LooksLikeStableCode(id))
        {
            key = id!.Trim().ToUpperInvariant();
            isoCode = key;
        }
        else if (!string.IsNullOrWhiteSpace(className))
        {
            key = NormalizeToken(className);
        }
        else if (!string.IsNullOrWhiteSpace(name))
        {
            key = NormalizeToken(name);
        }
        else if (!string.IsNullOrWhiteSpace(id))
        {
            key = NormalizeToken(id);
        }
        else
        {
            key = "unknown-region";
        }

        var aliases = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            key
        };

        AddAlias(aliases, isoCode);
        AddAlias(aliases, id);
        AddAlias(aliases, name);
        AddAlias(aliases, className);

        var displayName = FirstNonEmpty(name, Humanize(className), Humanize(id), key) ?? key;
        return new RegionIdentity(key, displayName, isoCode, aliases);
    }

    internal static string NormalizeToken(string value)
    {
        var builder = new StringBuilder(value.Length);
        var previousWasSeparator = false;

        foreach (var character in value.Trim().ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(character))
            {
                builder.Append(character);
                previousWasSeparator = false;
            }
            else if (!previousWasSeparator)
            {
                builder.Append('-');
                previousWasSeparator = true;
            }
        }

        return builder.ToString().Trim('-');
    }

    private static bool LooksLikeStableCode(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var trimmed = value.Trim();
        if (trimmed.All(char.IsDigit))
        {
            return false;
        }

        return trimmed.Length <= 5 &&
               trimmed.All(character => char.IsLetterOrDigit(character) || character is '-' or '_');
    }

    private static void AddAlias(ISet<string> aliases, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        aliases.Add(value.Trim());
        aliases.Add(NormalizeToken(value));
    }

    private static string? GetAttributeValue(XElement element, string localName)
    {
        return element.Attributes()
            .FirstOrDefault(attribute => attribute.Name.LocalName.Equals(localName, StringComparison.OrdinalIgnoreCase))
            ?.Value;
    }

    private static string? Humanize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return value.Replace('-', ' ').Replace('_', ' ').Trim();
    }

    private static string? FirstNonEmpty(params string?[] values)
    {
        return values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));
    }
}

internal sealed record RegionIdentity(
    string Key,
    string DisplayName,
    string? IsoCode,
    IReadOnlyCollection<string> Aliases);
