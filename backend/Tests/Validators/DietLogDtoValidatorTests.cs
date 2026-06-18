using FluentAssertions;
using HomeSync.Api.DTOs.Responses;
using HomeSync.Api.Validators;

namespace HomeSync.Api.Tests.Validators;

public class DietLogDtoValidatorTests
{
    private readonly DietLogDtoValidator _sut = new();

    [Fact]
    public async Task Validate_DtoValido_DevePassar()
    {
        var dto = new DietLogDto { Date = DateTime.UtcNow };

        var result = await _sut.ValidateAsync(dto);

        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public async Task Validate_DtoValidoComMetas_DevePassar()
    {
        var dto = new DietLogDto
        {
            Date = DateTime.UtcNow,
            CalorieGoal = 2000,
            ProteinGoal = 150,
            CarbGoal = 250,
            FatGoal = 70
        };

        var result = await _sut.ValidateAsync(dto);

        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public async Task Validate_DataVazia_DeveRetornarErroEmDate()
    {
        var dto = new DietLogDto { Date = default };

        var result = await _sut.ValidateAsync(dto);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Date");
    }

    [Fact]
    public async Task Validate_MetaCaloriasZero_DevePassar()
    {
        var dto = new DietLogDto { Date = DateTime.UtcNow, CalorieGoal = 0 };

        var result = await _sut.ValidateAsync(dto);

        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public async Task Validate_MetaCaloriasNegativa_DeveRetornarErroEmCalorieGoal()
    {
        var dto = new DietLogDto { Date = DateTime.UtcNow, CalorieGoal = -1 };

        var result = await _sut.ValidateAsync(dto);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "CalorieGoal");
    }

    [Fact]
    public async Task Validate_MetaProteinaZero_DevePassar()
    {
        var dto = new DietLogDto { Date = DateTime.UtcNow, ProteinGoal = 0 };

        var result = await _sut.ValidateAsync(dto);

        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public async Task Validate_MetaProteinaNegativa_DeveRetornarErroEmProteinGoal()
    {
        var dto = new DietLogDto { Date = DateTime.UtcNow, ProteinGoal = -10 };

        var result = await _sut.ValidateAsync(dto);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "ProteinGoal");
    }

    [Fact]
    public async Task Validate_MetaCarbNegativo_DeveRetornarErroEmCarbGoal()
    {
        var dto = new DietLogDto { Date = DateTime.UtcNow, CarbGoal = -5 };

        var result = await _sut.ValidateAsync(dto);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "CarbGoal");
    }

    [Fact]
    public async Task Validate_MetaGorduraNegativa_DeveRetornarErroEmFatGoal()
    {
        var dto = new DietLogDto { Date = DateTime.UtcNow, FatGoal = -0.1 };

        var result = await _sut.ValidateAsync(dto);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "FatGoal");
    }

    [Fact]
    public async Task Validate_MetasNulas_DevePassar()
    {
        var dto = new DietLogDto
        {
            Date = DateTime.UtcNow,
            CalorieGoal = null,
            ProteinGoal = null,
            CarbGoal = null,
            FatGoal = null
        };

        var result = await _sut.ValidateAsync(dto);

        result.IsValid.Should().BeTrue();
    }
}
