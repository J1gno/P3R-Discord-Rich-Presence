using p3rpc.rpc.Configuration;

namespace p3rpc.rpc.Template;

public class ModBase
{
    public virtual bool CanSuspend() => false;
    public virtual bool CanUnload() => false;
    public virtual void Suspend() { }
    public virtual void Resume() { }
    public virtual void Unload() { }
    public virtual void Disposing() { }
    public virtual void ConfigurationUpdated(Config configuration) { }
}
