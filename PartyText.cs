using System.Globalization;

namespace KilnParty;

internal static class PartyText
{
    internal static string Fit(string value, float width, Func<string, float> measure)
    {
        if (measure(value) <= width)
            return value;
        const string ellipsis = "…";
        if (measure(ellipsis) > width)
            return "";

        var starts = StringInfo.ParseCombiningCharacters(value);
        int low = 0;
        int high = starts.Length - 1;
        while (low < high)
        {
            int middle = (low + high + 1) / 2;
            if (measure(value[..starts[middle]] + ellipsis) <= width)
                low = middle;
            else
                high = middle - 1;
        }
        return value[..starts[low]] + ellipsis;
    }
    internal static (string Line, string Remaining) TakeLine(string value, float width, Func<string, float> measure)
    {
        if (measure(value) <= width)
            return (value, "");

        var starts = StringInfo.ParseCombiningCharacters(value);
        int count = 0;
        while (count + 1 < starts.Length && measure(value[..starts[count + 1]]) <= width)
            count++;

        if (count == 0)
            return ("", value);

        int end = starts[count];
        int separator = value.LastIndexOf(' ', end);
        if (separator > 0)
            end = separator;
        return (value[..end], value[end..].TrimStart());
    }

    internal static IEnumerable<string> Wrap(string value, float width, Func<string, float> measure)
    {
        while (value.Length > 0)
        {
            var (line, remaining) = TakeLine(value, width, measure);
            if (line.Length == 0)
                yield break;
            yield return line;
            value = remaining;
        }
    }
}
