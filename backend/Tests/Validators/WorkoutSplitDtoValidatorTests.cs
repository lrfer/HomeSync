using FluentAssertions;
using HomeSync.Api.DTOs.Responses;
using HomeSync.Api.Validators;

namespace HomeSync.Api.Tests.Validators;

public class WorkoutSplitDtoValidatorTests
{
    private readonly WorkoutSplitDtoValidator _sut = new();

    private static WorkoutSplitDto Valido() => new()
    {
        Title = "Push / Pull / Legs",
        Routines =
        {
            new WorkoutRoutineDto
            {
                Title = "Push",
                Exercises =
                {
                    new RoutineExerciseDto
                    {
                        Name = "Supino reto",
                        MuscleGroup = "chest",
                        RestSeconds = 120,
                        Sets =
                        {
                            new WorkoutSetDto { Type = "warmup", Reps = 12, WeightKg = 20 },
                            new WorkoutSetDto { Type = "normal", RepRangeStart = 8, RepRangeEnd = 12, WeightKg = 60 }
                        }
                    }
                }
            }
        }
    };

    [Fact]
    public async Task Validate_DivisaoCompleta_Passa()
    {
        (await _sut.ValidateAsync(Valido())).IsValid.Should().BeTrue();
    }

    [Fact]
    public async Task Validate_SemTitulo_Falha()
    {
        var dto = Valido();
        dto.Title = "";
        (await _sut.ValidateAsync(dto)).IsValid.Should().BeFalse();
    }

    [Fact]
    public async Task Validate_TipoDeSerieDesconhecido_Falha()
    {
        var dto = Valido();
        dto.Routines[0].Exercises[0].Sets[0].Type = "rest-pause";
        (await _sut.ValidateAsync(dto)).IsValid.Should().BeFalse();
    }

    [Fact]
    public async Task Validate_GrupoMuscularDesconhecido_Falha()
    {
        var dto = Valido();
        dto.Routines[0].Exercises[0].MuscleGroup = "peito";
        (await _sut.ValidateAsync(dto)).IsValid.Should().BeFalse();
    }

    [Fact]
    public async Task Validate_FaixaInvertida_Falha()
    {
        var dto = Valido();
        var set = dto.Routines[0].Exercises[0].Sets[1];
        set.RepRangeStart = 12;
        set.RepRangeEnd = 8;
        (await _sut.ValidateAsync(dto)).IsValid.Should().BeFalse();
    }

    [Fact]
    public async Task Validate_CargaNegativa_Falha()
    {
        var dto = Valido();
        dto.Routines[0].Exercises[0].Sets[0].WeightKg = -5;
        (await _sut.ValidateAsync(dto)).IsValid.Should().BeFalse();
    }

    [Fact]
    public async Task Validate_RotinasAcimaDoTeto_Falha()
    {
        var dto = Valido();
        for (var i = 0; i < WorkoutSplitDtoValidator.MaxRoutines; i++)
            dto.Routines.Add(new WorkoutRoutineDto { Title = $"Dia {i}" });
        (await _sut.ValidateAsync(dto)).IsValid.Should().BeFalse();
    }

    [Fact]
    public async Task Validate_SeriesAcimaDoTeto_Falha()
    {
        var dto = Valido();
        var sets = dto.Routines[0].Exercises[0].Sets;
        while (sets.Count <= WorkoutSplitDtoValidator.MaxSetsPerExercise)
            sets.Add(new WorkoutSetDto { Reps = 10 });
        (await _sut.ValidateAsync(dto)).IsValid.Should().BeFalse();
    }
}
