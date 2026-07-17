using FluentValidation.TestHelper;
using HomeSync.Api.DTOs.Requests;
using HomeSync.Api.Validators;

namespace HomeSync.Api.Tests.Validators;

// R20-B2: reset e troca de senha passam a aplicar a MESMA política do cadastro (8+ chars,
// maiúscula, dígito, especial). Antes gravavam qualquer senha ("1"/vazia).
public class PasswordValidatorsTests
{
    private readonly ResetPasswordRequestValidator _reset = new();
    private readonly ChangePasswordRequestValidator _change = new();

    [Theory]
    [InlineData("")]
    [InlineData("1")]
    [InlineData("senhafraca")]      // sem maiúscula/dígito/especial
    [InlineData("SenhaFraca")]      // sem dígito/especial
    [InlineData("SenhaFraca1")]     // sem especial
    public void ResetPassword_SenhaForaDaPolitica_Invalida(string senha)
    {
        var result = _reset.TestValidate(new ResetPasswordRequest { Token = "tok", NewPassword = senha });
        result.ShouldHaveValidationErrorFor(x => x.NewPassword);
    }

    [Fact]
    public void ResetPassword_SenhaForte_Valida()
    {
        var result = _reset.TestValidate(new ResetPasswordRequest { Token = "tok", NewPassword = "SenhaForte1!" });
        result.ShouldNotHaveValidationErrorFor(x => x.NewPassword);
    }

    [Fact]
    public void ResetPassword_TokenVazio_Invalido()
    {
        var result = _reset.TestValidate(new ResetPasswordRequest { Token = "", NewPassword = "SenhaForte1!" });
        result.ShouldHaveValidationErrorFor(x => x.Token);
    }

    [Theory]
    [InlineData("")]
    [InlineData("1")]
    [InlineData("SenhaFraca1")]     // sem especial
    public void ChangePassword_NovaSenhaForaDaPolitica_Invalida(string senha)
    {
        var result = _change.TestValidate(new ChangePasswordRequest { CurrentPassword = "AtualForte1!", NewPassword = senha });
        result.ShouldHaveValidationErrorFor(x => x.NewPassword);
    }

    [Fact]
    public void ChangePassword_SenhasFortes_Valida()
    {
        var result = _change.TestValidate(new ChangePasswordRequest { CurrentPassword = "AtualForte1!", NewPassword = "NovaForte1!" });
        result.ShouldNotHaveValidationErrorFor(x => x.NewPassword);
    }

    [Fact]
    public void ChangePassword_SenhaAtualVazia_Invalida()
    {
        var result = _change.TestValidate(new ChangePasswordRequest { CurrentPassword = "", NewPassword = "NovaForte1!" });
        result.ShouldHaveValidationErrorFor(x => x.CurrentPassword);
    }
}
