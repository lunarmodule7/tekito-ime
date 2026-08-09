using AiIme.Native;

namespace AiIme.Hotkeys;

public sealed record HotkeySpec(uint Modifiers, uint VirtualKey)
{
    // Win+Space is reserved by Windows itself (input language switch); Ctrl+Alt+Space was
    // also found already registered (ERROR_HOTKEY_ALREADY_REGISTERED, likely the remote/VM
    // console client) during scaffolding on this environment. Ctrl+Shift+Space tested free.
    public static HotkeySpec Default { get; } =
        new(NativeMethods.MOD_CONTROL | NativeMethods.MOD_SHIFT | NativeMethods.MOD_NOREPEAT, 0x20);

    public static HotkeySpec Parse(string modifiers, string key)
    {
        uint mod = NativeMethods.MOD_NOREPEAT;
        foreach (var part in modifiers.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            mod |= part.ToLowerInvariant() switch
            {
                "win" => NativeMethods.MOD_WIN,
                "ctrl" or "control" => NativeMethods.MOD_CONTROL,
                "alt" => NativeMethods.MOD_ALT,
                "shift" => NativeMethods.MOD_SHIFT,
                _ => 0u,
            };
        }

        uint vk = key.ToUpperInvariant() switch
        {
            "SPACE" => 0x20,
            _ when key.Length == 1 => key.ToUpperInvariant()[0],
            _ => 0x20,
        };

        return new HotkeySpec(mod, vk);
    }
}
