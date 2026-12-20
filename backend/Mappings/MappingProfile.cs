using AutoMapper;
using HomeSync.Api.DTOs.Requests;
using HomeSync.Api.DTOs.Responses;
using HomeSync.Api.Models;

namespace HomeSync.Api.Mappings;

public class MappingProfile : Profile
{
    public MappingProfile()
    {
        CreateMap<PantryItem, PantryItemDto>().ReverseMap();
        // TagPath é só de ENTRADA (o controller o resolve em TagId) — não existe na entidade.
        CreateMap<ShoppingItem, ShoppingItemDto>()
            .ForMember(d => d.TagPath, o => o.Ignore())
            .ReverseMap();
        CreateMap<PurchaseRecord, PurchaseRecordDto>();
        CreateMap<PurchaseRecordItem, PurchaseRecordItemDto>();
        CreateMap<Tag, TagDto>()
            .ForMember(d => d.ItemCount, o => o.Ignore())
            .ForMember(d => d.Children, o => o.Ignore());
        CreateMap<Recipe, RecipeDto>().ReverseMap();
        CreateMap<User, UserDto>().ReverseMap();
        CreateMap<Family, FamilyDto>().ReverseMap();
        CreateMap<DietLog, DietLogDto>().ReverseMap();
        CreateMap<MealPlan, MealPlanDto>().ReverseMap();
        CreateMap<MealPlanEntry, MealPlanEntryDto>().ReverseMap();
        CreateMap<WorkoutSplit, WorkoutSplitDto>().ReverseMap();
        CreateMap<WorkoutRoutine, WorkoutRoutineDto>().ReverseMap();
        CreateMap<RoutineExercise, RoutineExerciseDto>().ReverseMap();
        CreateMap<WorkoutSet, WorkoutSetDto>().ReverseMap();
        CreateMap<UserProfile, UserProfileDto>().ReverseMap();
    }
}
