using p3rpc.rpc.Configuration;
using Reloaded.Hooks.ReloadedII.Interfaces;
using Reloaded.Mod.Interfaces;

namespace p3rpc.rpc.Template;

public class ModContext
{
    public IModLoader ModLoader { get; set; } = null!;
    public IReloadedHooks? Hooks { get; set; }
    public ILogger Logger { get; set; } = null!;
    public Config Configuration { get; set; } = null!;
    public IModConfig ModConfig { get; set; } = null!;
    public IMod Owner { get; set; } = null!;
}
