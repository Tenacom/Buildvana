// A fixture for lint-docs-ids.cs. The code holds FIX1000, FIX1001, FIX1100, FIX1101, FIX1150, FIX2000, and FIX3001.
// FIX1999 is outside a quoted string, so the code does not hold it. The tool detects no comment.
internal static class Codes
{
    public const string First = "FIX1000";
    public const string Second = "FIX1001: The second message.";
    public const string WrongRange = "FIX1100";
    public const string Unlisted = "FIX1101";
    public const string ByHeading = "FIX1150";
    public const string NoRange = "FIX2000";
    public const string Retired = "FIX3001";

    // Neither a closing quote nor a colon follows the id, so the code does not hold FIX1002.
    public const string NotAnId = "FIX1002 is mentioned in a sentence.";
}
