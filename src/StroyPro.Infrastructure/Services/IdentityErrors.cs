using Microsoft.AspNetCore.Identity;
using StroyPro.Application.Common;

namespace StroyPro.Infrastructure.Services;

/// <summary>Ошибки Identity на таджикском.</summary>
public static class IdentityErrors
{
    public static void ThrowIfFailed(IdentityResult result)
    {
        if (result.Succeeded)
            return;
        var error = result.Errors.First();
        throw error.Code switch
        {
            "PasswordMismatch" => new BusinessException("Пароли ҳозира нодуруст аст"),
            "PasswordTooShort" => new BusinessException("Парол бояд ҳадди ақал 8 аломат дошта бошад"),
            "PasswordRequiresDigit" => new BusinessException("Парол бояд ҳадди ақал як рақам дошта бошад"),
            "DuplicateUserName" => BusinessException.Conflict("Корманд бо ин рақами телефон аллакай ҳаст"),
            "ConcurrencyFailure" => BusinessException.Conflict("Маълумот иваз шудааст, боз кӯшиш кунед"),
            _ => new BusinessException("Маълумот қабул нашуд")
        };
    }
}
