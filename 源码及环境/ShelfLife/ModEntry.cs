namespace ProbablyStolen.ShelfLife
{
    public sealed class ModEntry : IMod
    {
        public void Init(ModManifest manifest)
        {
            ShelfLifeRuntime.Log = new ModLog(manifest);
            ShelfLifeRuntime.Log.Log("食物保质期 0.1.1：水和酒类保留原版设置；其他食品饮料使用原生标签、标签机和冰箱。");
        }

        public void OnEnable()
        {
            ModHook.OnGameLoadedLate += ShelfLifeRuntime.PrepareAll;
            ModHook.OnGoingSleepEarly += ShelfLifeRuntime.PrepareAll;
            ModHook.OnCreateTooltipEarly += ShelfLifeRuntime.BeforeTooltip;
            ModHook.OnCreateTooltipLate += ShelfLifeRuntime.AfterTooltip;
        }

        public void OnDisable()
        {
            ModHook.OnGameLoadedLate -= ShelfLifeRuntime.PrepareAll;
            ModHook.OnGoingSleepEarly -= ShelfLifeRuntime.PrepareAll;
            ModHook.OnCreateTooltipEarly -= ShelfLifeRuntime.BeforeTooltip;
            ModHook.OnCreateTooltipLate -= ShelfLifeRuntime.AfterTooltip;
        }
    }
}
