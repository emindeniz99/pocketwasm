// What stands around event.cs, the text of the website: short names for the functions of the game that wit-bindgen wrote, and the class that it looks for.
global using Garden = PluginWorld.wit.Imports.guest.garden.IGardenImports;
global using Windows = PluginWorld.wit.Imports.guest.windows.IWindowsImports;

namespace PluginWorld.wit.Exports.guest.@event;

public class EventExportsImpl : IEventExports
{
    public static void OnEvent() => Event.OnEvent();

    public static void OnWindow(int window, string part) => Event.OnWindow(window, part);
}
