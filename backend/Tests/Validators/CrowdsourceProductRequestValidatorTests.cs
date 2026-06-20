using Xunit;
using FluentValidation.TestHelper;
using HomeSync.Api.DTOs.Requests;
using HomeSync.Api.Validators;

namespace HomeSync.Api.Tests.Validators
{
    public class CrowdsourceProductRequestValidatorTests
    {
        private readonly CrowdsourceProductRequestValidator _validator;

        public CrowdsourceProductRequestValidatorTests()
        {
            _validator = new CrowdsourceProductRequestValidator();
        }

        [Fact]
        public void Should_Have_Error_When_Barcode_Is_Null_Or_Empty()
        {
            var model = new CrowdsourceProductRequest { Barcode = "" };
            var result = _validator.TestValidate(model);
            result.ShouldHaveValidationErrorFor(x => x.Barcode)
                  .WithErrorMessage("error.validation.barcodeRequired");
        }

        [Fact]
        public void Should_Have_Error_When_Barcode_Is_Invalid_Format()
        {
            var model = new CrowdsourceProductRequest { Barcode = "123" }; // less than 8
            var result = _validator.TestValidate(model);
            result.ShouldHaveValidationErrorFor(x => x.Barcode)
                  .WithErrorMessage("error.validation.barcodeInvalidFormat");
                  
            model.Barcode = "123456789012345"; // more than 14
            result = _validator.TestValidate(model);
            result.ShouldHaveValidationErrorFor(x => x.Barcode);

            model.Barcode = "ABC12345"; // not digits
            result = _validator.TestValidate(model);
            result.ShouldHaveValidationErrorFor(x => x.Barcode);
        }

        [Fact]
        public void Should_Have_Error_When_Macros_Are_Negative()
        {
            var model = new CrowdsourceProductRequest { Calories = -1, Carbs = -5, Proteins = -10, Fats = -2, Fiber = -1, Sodium = -50 };
            var result = _validator.TestValidate(model);
            
            result.ShouldHaveValidationErrorFor(x => x.Calories).WithErrorMessage("error.validation.macrosMustBePositive");
            result.ShouldHaveValidationErrorFor(x => x.Carbs);
            result.ShouldHaveValidationErrorFor(x => x.Proteins);
            result.ShouldHaveValidationErrorFor(x => x.Fats);
            result.ShouldHaveValidationErrorFor(x => x.Fiber);
            result.ShouldHaveValidationErrorFor(x => x.Sodium);
        }

        [Fact]
        public void Should_Have_Error_When_Macros_Are_Above_Ceiling()
        {
            var model = new CrowdsourceProductRequest { Calories = 15000, Carbs = 1001, Proteins = 1001, Fats = 1001, Fiber = 1001, Sodium = 150000 };
            var result = _validator.TestValidate(model);
            
            result.ShouldHaveValidationErrorFor(x => x.Calories).WithErrorMessage("error.validation.macrosTooHigh");
            result.ShouldHaveValidationErrorFor(x => x.Carbs);
            result.ShouldHaveValidationErrorFor(x => x.Proteins);
            result.ShouldHaveValidationErrorFor(x => x.Fats);
            result.ShouldHaveValidationErrorFor(x => x.Fiber);
            result.ShouldHaveValidationErrorFor(x => x.Sodium);
        }

        [Fact]
        public void Should_Not_Have_Error_When_Payload_Is_Valid()
        {
            var model = new CrowdsourceProductRequest 
            { 
                Barcode = "12345678", 
                Name = "Valid Product", 
                Brand = "Valid Brand",
                Calories = 100,
                Carbs = 10,
                Proteins = 5,
                Fats = 2,
                Fiber = 1,
                Sodium = 100
            };
            var result = _validator.TestValidate(model);
            
            result.ShouldNotHaveAnyValidationErrors();
        }
    }
}
