namespace CommonHelpers.Modules
{
    /// <summary>Common start/stop bookkeeping for hosted modules.</summary>
    public abstract class ToolModuleBase : IToolModule
    {
        public abstract string Id { get; }
        public abstract string Title { get; }
        public abstract string Description { get; }
        public abstract string IconGlyph { get; }

        public bool IsRunning { get; private set; }
        public string? LastError { get; protected set; }

        public abstract IReadOnlyList<ModuleOption> Options { get; }

        public void Start()
        {
            if (IsRunning)
                return;

            LastError = null;
            try
            {
                OnStart();
                IsRunning = true;
                Log.TraceLine("Module {0}: started", Id);
            }
            catch (Exception e)
            {
                LastError = e.Message;
                Log.TraceException("Module", Id, e);
                try { OnStop(); } catch { }
                throw;
            }
        }

        public void Stop()
        {
            if (!IsRunning)
                return;

            IsRunning = false;
            try
            {
                OnStop();
                Log.TraceLine("Module {0}: stopped", Id);
            }
            catch (Exception e)
            {
                Log.TraceException("Module", Id, e);
            }
        }

        public virtual void OnPanelVisibilityChanged(bool visible)
        {
        }

        protected abstract void OnStart();
        protected abstract void OnStop();

        public void Dispose()
        {
            Stop();
            GC.SuppressFinalize(this);
        }
    }
}
