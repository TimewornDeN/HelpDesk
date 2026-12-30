namespace HelpDesk.API.Common;

public static class ETagHelper
{
    public static string Generate(uint version)
    {
        return $"\"{version}\"";
    }
}