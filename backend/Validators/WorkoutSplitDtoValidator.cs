using FluentValidation;
using HomeSync.Api.DTOs.Responses;
using HomeSync.Api.Models;

namespace HomeSync.Api.Validators;

public class WorkoutSplitDtoValidator : AbstractValidator<WorkoutSplitDto>
{
    // Tetos folgados para uso real (uma divisão de 7 dias, ~12 exercícios, ~6 séries) que
    // impedem o cliente de mandar uma coluna JSON ilimitada.
    public const int MaxRoutines = 14;
    public const int MaxExercisesPerRoutine = 40;
    public const int MaxSetsPerExercise = 20;

    public WorkoutSplitDtoValidator()
    {
        RuleFor(x => x.Title)
            .NotEmpty().WithMessage("error.validation.required")
            .MaximumLength(100).WithMessage("error.validation.maxLength");

        RuleFor(x => x.Notes)
            .MaximumLength(255).WithMessage("error.validation.maxLength");

        RuleFor(x => x.Routines)
            .NotNull().WithMessage("error.validation.required")
            .Must(r => r == null || r.Count <= MaxRoutines).WithMessage("error.validation.maxLength");

        RuleForEach(x => x.Routines).ChildRules(routine =>
        {
            routine.RuleFor(r => r.Title)
                .NotEmpty().WithMessage("error.validation.required")
                .MaximumLength(100).WithMessage("error.validation.maxLength");
            routine.RuleFor(r => r.Notes)
                .MaximumLength(500).WithMessage("error.validation.maxLength");
            routine.RuleFor(r => r.Id)
                .MaximumLength(64).WithMessage("error.validation.maxLength");
            routine.RuleFor(r => r.Exercises)
                .NotNull().WithMessage("error.validation.required")
                .Must(e => e == null || e.Count <= MaxExercisesPerRoutine).WithMessage("error.validation.maxLength");

            routine.RuleForEach(r => r.Exercises).ChildRules(exercise =>
            {
                exercise.RuleFor(e => e.Name)
                    .NotEmpty().WithMessage("error.validation.required")
                    .MaximumLength(100).WithMessage("error.validation.maxLength");
                exercise.RuleFor(e => e.MuscleGroup)
                    .Must(m => MuscleGroups.All.Contains(m)).WithMessage("error.validation.invalid");
                exercise.RuleFor(e => e.Notes)
                    .MaximumLength(500).WithMessage("error.validation.maxLength");
                exercise.RuleFor(e => e.RestSeconds)
                    .InclusiveBetween(0, 3600).When(e => e.RestSeconds.HasValue).WithMessage("error.validation.invalid");
                exercise.RuleFor(e => e.SupersetId)
                    .GreaterThanOrEqualTo(0).When(e => e.SupersetId.HasValue).WithMessage("error.validation.notNegative");
                exercise.RuleFor(e => e.Sets)
                    .NotNull().WithMessage("error.validation.required")
                    .Must(s => s == null || s.Count <= MaxSetsPerExercise).WithMessage("error.validation.maxLength");

                exercise.RuleForEach(e => e.Sets).ChildRules(set =>
                {
                    set.RuleFor(s => s.Type)
                        .Must(t => WorkoutSetTypes.All.Contains(t)).WithMessage("error.validation.invalid");
                    set.RuleFor(s => s.Reps)
                        .InclusiveBetween(0, 1000).When(s => s.Reps.HasValue).WithMessage("error.validation.invalid");
                    set.RuleFor(s => s.RepRangeStart)
                        .InclusiveBetween(0, 1000).When(s => s.RepRangeStart.HasValue).WithMessage("error.validation.invalid");
                    set.RuleFor(s => s.RepRangeEnd)
                        .InclusiveBetween(0, 1000).When(s => s.RepRangeEnd.HasValue).WithMessage("error.validation.invalid");
                    set.RuleFor(s => s)
                        .Must(s => s.RepRangeStart <= s.RepRangeEnd)
                        .When(s => s.RepRangeStart.HasValue && s.RepRangeEnd.HasValue)
                        .WithMessage("error.validation.invalid");
                    set.RuleFor(s => s.WeightKg)
                        .InclusiveBetween(0, 2000).When(s => s.WeightKg.HasValue).WithMessage("error.validation.invalid");
                    set.RuleFor(s => s.DurationSeconds)
                        .InclusiveBetween(0, 86400).When(s => s.DurationSeconds.HasValue).WithMessage("error.validation.invalid");
                    set.RuleFor(s => s.DistanceMeters)
                        .InclusiveBetween(0, 1_000_000).When(s => s.DistanceMeters.HasValue).WithMessage("error.validation.invalid");
                });
            });
        });
    }
}

public class ReorderWorkoutSplitsRequestValidator : AbstractValidator<ReorderWorkoutSplitsRequest>
{
    public ReorderWorkoutSplitsRequestValidator()
    {
        RuleFor(x => x.OrderedIds)
            .NotNull().WithMessage("error.validation.required")
            .Must(ids => ids == null || ids.Count <= 50).WithMessage("error.validation.maxLength");
    }
}
