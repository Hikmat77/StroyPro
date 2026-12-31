using System.Text;

namespace StroyPro.Domain.Rules;

/// <summary>
/// Приводит текст к виду для поиска: нижний регистр, без лишних пробелов, таджикские буквы как русские
/// (на многих телефонах нет ҷ, ӣ, қ, поэтому «чигари» должно находить «ҷигарӣ»).
/// </summary>
public static class SearchText
{
    public static string Normalize(string? text)
    {
        var result = new StringBuilder();
        foreach (var c in (text ?? "").ToLowerInvariant())
        {
            if (char.IsWhiteSpace(c))
            {
                if (result.Length > 0 && result[^1] != ' ')
                    result.Append(' ');
                continue;
            }
            result.Append(c switch
            {
                'ғ' => 'г', 'ӣ' => 'и', 'қ' => 'к', 'ӯ' => 'у', 'ҳ' => 'х', 'ҷ' => 'ч', 'ё' => 'е',
                _ => c
            });
        }
        return result.ToString().TrimEnd();
    }

    public static string[] Words(string? text) =>
        Normalize(text).Split(' ', StringSplitOptions.RemoveEmptyEntries);
}
