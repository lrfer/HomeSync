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
        CreateMap<ShoppingItem, ShoppingItemDto>().ReverseMap();
        CreateMap<Recipe, RecipeDto>().ReverseMap();
        CreateMap<User, UserDto>().ReverseMap();
        CreateMap<Family, FamilyDto>().ReverseMap();
        CreateMap<DietLog, DietLogDto>().ReverseMap();
        CreateMap<MealPlan, MealPlanDto>().ReverseMap();
        CreateMap<MealPlanEntry, MealPlanEntryDto>().ReverseMap();
        CreateMap<UserProfile, UserProfileDto>().ReverseMap();
    }
}
