using Payani.BuildingBlocks.Application.Results;

namespace Payani.BuildingBlocks.Tests.Application;

public sealed class ResultTests
{
    [Fact]
    public void Success_carries_value()
    {
        Result<int> result = 42;

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(42);
        result.Error.ShouldBe(Error.None);
    }

    [Fact]
    public void Failure_carries_error_and_hides_value()
    {
        Result<int> result = Error.NotFound("trip.not_found", "Trip was not found.");

        result.IsFailure.ShouldBeTrue();
        result.Error.Type.ShouldBe(ErrorType.NotFound);
        Should.Throw<InvalidOperationException>(() => result.Value);
    }

    [Fact]
    public void Match_picks_the_right_branch()
    {
        Result<int> ok = 1;
        Result<int> failed = Error.Conflict("seat.taken", "Seat already booked.");

        ok.Match(value => $"ok {value}", error => error.Code).ShouldBe("ok 1");
        failed.Match(value => $"ok {value}", error => error.Code).ShouldBe("seat.taken");
    }

    [Fact]
    public void Failure_without_error_is_not_allowed()
    {
        Should.Throw<ArgumentException>(() => Result.Failure(Error.None));
    }
}
