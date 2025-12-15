public class WindowProfile
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Name { get; set; } = "Новый профиль";
    public string Hotkey { get; set; } = "Ctrl+Alt+1"; // в формате NHotkey
    public List<WindowPlacement> Windows { get; set; } = new();
}

public class WindowPlacement
{
    public string WindowDefinitionId { get; set; } = "";
    public int X { get; set; }
    public int Y { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
}