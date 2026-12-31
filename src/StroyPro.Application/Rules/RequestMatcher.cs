using StroyPro.Domain.Rules;

namespace StroyPro.Application.Rules;

/// <summary>
/// Одно и то же спросили разными словами? «краскаи ҷигарӣ» = «Краска чигари». Числа должны совпадать точно:
/// «труба 20» и «труба 25» — разные товары.
/// </summary>
public static class RequestMatcher
{
    private const int MinFuzzyLength = 5;

    public static bool IsSame(string first, string second)
    {
        var a = SearchText.Words(first);
        var rest = SearchText.Words(second).ToList();
        if (a.Length == 0 || a.Length != rest.Count)
            return false;

        // Сначала точные совпадения, потом похожие: порядок слов не важен
        var unmatched = a.Where(word => !rest.Remove(word)).ToList();
        return unmatched.All(word => rest.Find(other => IsSimilar(word, other)) is { } match && rest.Remove(match));
    }

    /// <summary>Отличие в одну букву в достаточно длинном слове без цифр.</summary>
    private static bool IsSimilar(string a, string b)
    {
        if (Math.Min(a.Length, b.Length) < MinFuzzyLength || a.Any(char.IsDigit) || b.Any(char.IsDigit))
            return false;
        if (Math.Abs(a.Length - b.Length) > 1)
            return false;

        var start = 0;
        while (start < a.Length && start < b.Length && a[start] == b[start])
            start++;
        var (restA, restB) = (a[start..], b[start..]);
        return a.Length == b.Length
            ? restA.Length == 0 || restA[1..] == restB[1..]
            : a.Length > b.Length ? restA[1..] == restB : restA == restB[1..];
    }
}
