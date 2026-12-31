namespace StroyPro.Application.DTOs;

/// <summary>Часть оплаты: счёт и сумма.</summary>
public record PaymentInputDto(int PaymentAccountId, decimal Amount);

public record PaymentDto(int PaymentAccountId, string PaymentAccountName, decimal Amount);
