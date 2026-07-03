namespace HomeSync.Api.Services;

public interface IUnitConverterService
{
    double Convert(string ingredientName, double quantity, string fromUnit, string toUnit);
}
