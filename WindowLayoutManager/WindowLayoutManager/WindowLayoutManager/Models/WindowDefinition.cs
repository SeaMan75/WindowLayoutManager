public class WindowDefinition
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string ProcessName { get; set; } = "";
    public string WindowTitle { get; set; } = "";
    public string WindowClass { get; set; } = "";
    public string ExecutablePath { get; set; } = "";
}