using FluentValidation;
using Payani.BuildingBlocks.Application.Results;
using Payani.BuildingBlocks.Application.Validation;

namespace Payani.BuildingBlocks.Tests.Application;

public sealed class PayaniRulesTests
{
    [Theory]
    [InlineData("0771234567", "+94771234567")]
    [InlineData("94771234567", "+94771234567")]
    [InlineData("+94 77 123 4567", "+94771234567")]
    [InlineData("+447700900123", "+447700900123")]
    public void Phone_numbers_are_normalised(string input, string expected)
    {
        PayaniRules.NormalizeSriLankaPhone(input).ShouldBe(expected);
    }

    [Theory]
    [InlineData("+94771234567", true)]
    [InlineData("+447700900123", true)]
    [InlineData("0771234567", false)]
    [InlineData("", false)]
    public void E164_rule(string phone, bool valid)
    {
        new PhoneValidator().Validate(new Passenger(phone, "200012345678")).Errors
            .Any(error => error.PropertyName == nameof(Passenger.Phone)).ShouldBe(!valid);
    }

    [Theory]
    [InlineData("123456789V", true)]
    [InlineData("123456789x", true)]
    [InlineData("200012345678", true)]
    [InlineData("12345678V", false)]
    [InlineData("ABCDEFGHIJ", false)]
    public void Nic_rule(string nic, bool valid)
    {
        new PhoneValidator().Validate(new Passenger("+94771234567", nic)).IsValid.ShouldBe(valid);
    }

    [Fact]
    public async Task Validation_errors_become_an_error_with_details()
    {
        var error = await new PhoneValidator().ValidateToErrorAsync(new Passenger("bad", "bad"), TestContext.Current.CancellationToken);

        error.ShouldNotBeNull();
        error.Type.ShouldBe(ErrorType.Validation);
        error.Details!.Keys.ShouldBe([nameof(Passenger.Phone), nameof(Passenger.Nic)], ignoreOrder: true);
    }

    private sealed record Passenger(string Phone, string Nic);

    private sealed class PhoneValidator : AbstractValidator<Passenger>
    {
        public PhoneValidator()
        {
            RuleFor(passenger => passenger.Phone).E164Phone();
            RuleFor(passenger => passenger.Nic).SriLankaNic();
        }
    }
}
