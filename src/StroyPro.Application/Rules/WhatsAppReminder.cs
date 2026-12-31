using StroyPro.Domain.Rules;

namespace StroyPro.Application.Rules;

/// <summary>Ссылка, которая открывает WhatsApp с готовым вежливым текстом о долге.</summary>
public static class WhatsAppReminder
{
    public static string? Link(string? phone, string customerName, decimal balance, DateOnly? dueDate)
    {
        if (PhoneNumber.Normalize(phone) is not { } normalized || balance <= 0)
            return null;
        var due = dueDate is { } date ? $" Мӯҳлаташ: {date:dd.MM.yyyy}." : "";
        var text = $"Ассалому алейкум, {customerName}! Аз мағозаи масолеҳи сохтмонӣ. " +
                   $"Қарзи шумо {Money.Format(balance)} сомонӣ аст.{due} Лутфан, пардохт кунед. Раҳмат!";
        return $"https://wa.me/{normalized[1..]}?text={Uri.EscapeDataString(text)}";
    }
}
