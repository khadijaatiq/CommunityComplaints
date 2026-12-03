using CommunityComplaints.Services;

namespace CommunityComplaints.UnitTests;

// Unit tests for the complaint rules. No database, no web server: each test runs in milliseconds.
// Naming: Method_Situation_ExpectedResult. Layout: Arrange, Act, Assert.
public class ComplaintRulesTests
{
    private const string ValidTitle = "Leaking kitchen tap";
    private const string ValidDescription = "The kitchen tap has been leaking for two days.";

    [Fact]
    public void ValidateNewComplaint_AllFieldsValid_ReturnsNoErrors()
    {
        var errors = ComplaintRules.ValidateNewComplaint(ValidTitle, ValidDescription, "Plumbing", "High");

        errors.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Tap")]       // 3 characters
    [InlineData("Leak")]      // 4 characters: one below the minimum
    [InlineData("   Leak  ")] // spaces do not count
    public void ValidateNewComplaint_TitleTooShort_ReturnsTitleError(string? title)
    {
        var errors = ComplaintRules.ValidateNewComplaint(title, ValidDescription, "Plumbing", "High");

        errors.ShouldContain(e => e.Field == "Title");
    }

    [Fact]
    public void ValidateNewComplaint_TitleExactlyFiveCharacters_IsAccepted()
    {
        var errors = ComplaintRules.ValidateNewComplaint("Leaks", ValidDescription, "Plumbing", "High");

        errors.ShouldNotContain(e => e.Field == "Title");
    }

    [Theory]
    [InlineData(19, true)]    // one below the minimum of 20
    [InlineData(20, false)]   // exactly the minimum
    [InlineData(1000, false)] // exactly the maximum
    [InlineData(1001, true)]  // one above the maximum
    public void ValidateNewComplaint_DescriptionLength_IsCheckedAtTheBoundaries(int length, bool expectError)
    {
        var description = new string('x', length);

        var errors = ComplaintRules.ValidateNewComplaint(ValidTitle, description, "Plumbing", "High");

        errors.Any(e => e.Field == "Description").ShouldBe(expectError);
    }

    [Theory]
    [InlineData("Plumbing", "Urgent")]   // unknown urgency
    [InlineData("Gardening", "High")]    // unknown category
    public void ValidateNewComplaint_UnknownCategoryOrUrgency_ReturnsError(string category, string urgency)
    {
        var errors = ComplaintRules.ValidateNewComplaint(ValidTitle, ValidDescription, category, urgency);

        errors.ShouldNotBeEmpty();
    }

    [Theory]
    [InlineData(ComplaintRules.Open, true)]
    [InlineData(ComplaintRules.InProgress, false)]
    [InlineData(ComplaintRules.Resolved, false)]
    [InlineData(ComplaintRules.Cancelled, false)]
    public void CanCancel_OnlyOpenComplaints_CanBeCancelled(string status, bool expected)
    {
        ComplaintRules.CanCancel(status).ShouldBe(expected);
    }

    [Fact]
    public void StatusAfterAssignment_OpenComplaint_MovesToInProgress()
    {
        ComplaintRules.StatusAfterAssignment(ComplaintRules.Open).ShouldBe(ComplaintRules.InProgress);
    }
}