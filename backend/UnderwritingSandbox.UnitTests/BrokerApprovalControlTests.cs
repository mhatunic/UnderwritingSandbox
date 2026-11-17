using UnderwritingSandbox.Domain.Controls;

namespace UnderwritingSandbox.UnitTests;

public class BrokerApprovalControlTests
{
    [Theory]
    [InlineData(ControlStage.Quote)]
    [InlineData(ControlStage.Bind)]
    public void ApprovedBroker_AtQuoteOrBind_ReturnsPassed(ControlStage stage)
    {
        var result = BrokerApprovalControl.Evaluate(true, true, "EUROPE", stage);
        Assert.Equal(ControlStatus.Passed, result.Status);
        Assert.False(string.IsNullOrWhiteSpace(result.Message));
    }

    [Fact]
    public void UnapprovedBroker_AtQuoteInEurope_ReturnsAmberWithMessage()
    {
        // Arrange
        const string region = "EUROPE";
        // Act
        var result = BrokerApprovalControl.Evaluate(true, false, region, ControlStage.Quote);
        // Assert
        Assert.Equal(ControlStatus.Amber, result.Status);
        Assert.False(string.IsNullOrWhiteSpace(result.Message));
    }

    [Fact]
    public void UnapprovedBroker_AtBind_ReturnsFailed()
    {
        var result = BrokerApprovalControl.Evaluate(true, false, "EUROPE", ControlStage.Bind);
        Assert.Equal(ControlStatus.Failed, result.Status);
    }

    [Theory]
    [InlineData(ControlStage.Quote)]
    [InlineData(ControlStage.Bind)]
    public void UnknownBroker_AtQuoteOrBind_ReturnsFailed(ControlStage stage)
    {
        var result = BrokerApprovalControl.Evaluate(false, null, "EUROPE", stage);
        Assert.Equal(ControlStatus.Failed, result.Status);
    }

    [Fact]
    public void MissingApproval_AtQuote_ReturnsFailed()
    {
        var result = BrokerApprovalControl.Evaluate(true, null, "EUROPE", ControlStage.Quote);
        Assert.Equal(ControlStatus.Failed, result.Status);
    }

    [Fact]
    public void UnapprovedBroker_WithNormalizedEuropeRegion_ReturnsAmber()
    {
        var result = BrokerApprovalControl.Evaluate(true, false, " Europe ", ControlStage.Quote);
        Assert.Equal(ControlStatus.Amber, result.Status);
    }

    [Fact]
    public void UnknownStage_EvenForApprovedBroker_ReturnsFailed()
    {
        var result = BrokerApprovalControl.Evaluate(true, true, "EUROPE", (ControlStage)99);
        Assert.Equal(ControlStatus.Failed, result.Status);
    }

    [Fact]
    public void MissingRegion_EvenForApprovedBroker_ReturnsFailed()
    {
        var result = BrokerApprovalControl.Evaluate(true, true, " ", ControlStage.Quote);
        Assert.Equal(ControlStatus.Failed, result.Status);
    }
}
