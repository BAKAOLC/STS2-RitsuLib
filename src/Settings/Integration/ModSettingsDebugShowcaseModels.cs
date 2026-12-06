using STS2RitsuLib.Ui.Toast;
using STS2RitsuLib.Utils.Persistence;

namespace STS2RitsuLib.Settings
{
    internal enum ModSettingsDebugShowcaseMode
    {
        Compact,
        Balanced,
        Detailed,
    }

    internal sealed record ModSettingsDebugShowcaseListDetail(string Label, string Value);

    internal sealed record ModSettingsDebugShowcaseListItem(
        string Name,
        int Weight,
        bool Enabled,
        string Tag,
        List<ModSettingsDebugShowcaseListDetail> Details);

    internal sealed class ModSettingsDebugShowcaseState
    {
        private int _nextItemIndex = 4;

        public bool ToggleValue { get; set; } = true;
        public double SliderValue { get; set; } = 35d;
        public int IntSliderValue { get; set; } = 2;
        public string ChoiceValue { get; set; } = "balanced";
        public string ChoiceDropdownValue { get; set; } = "preview_dd_0";
        public ModSettingsDebugShowcaseMode ModeValue { get; set; } = ModSettingsDebugShowcaseMode.Balanced;
        public string StringValue { get; set; } = "Single line";
        public string StringMultiValue { get; set; } = "First line\nSecond line";
        public string ValidatedStringValue { get; set; } = "ritsu-demo";
        public int ActionCount { get; set; }
        public int ToastCount { get; set; }
        public int ProgressToastStep { get; set; }
        public RitsuToastHandle? ActiveProgressToast { get; set; }

        public List<ModSettingsDebugShowcaseListItem> ListItems { get; set; } =
        [
            new("Sample A", 3, true, "alpha", [new("Author", "Ritsu"), new("Mode", "Default")]),
            new("Sample B", 1, false, "beta", [new("Author", "Debug")]),
            new("Sample C", 5, true, "gamma", [new("Mode", "Experimental"), new("Tier", "Rare")]),
        ];

        public ModSettingsDebugShowcaseListItem CreateListItem()
        {
            var index = _nextItemIndex++;
            return new($"Sample {index}", index, index % 2 == 0,
                $"tag-{index}", [new("Author", $"User {index}")]);
        }
    }

    internal sealed class ModSettingsDebugShowcaseBinding<TValue>
        : IDefaultModSettingsValueBinding<TValue>, ITransientModSettingsBinding, IModSettingsUiRefreshEquivalence,
            IModSettingsUiRefreshPropagation
    {
        private readonly Action<TValue> _afterWrite;
        private readonly Func<TValue> _defaultValueFactory;
        private readonly IModSettingsValueBinding<TValue> _inner;

        public ModSettingsDebugShowcaseBinding(
            IModSettingsValueBinding<TValue> inner,
            Action<TValue> afterWrite,
            Func<TValue>? defaultValueFactory = null)
        {
            _inner = inner;
            _afterWrite = afterWrite;
            if (defaultValueFactory != null)
            {
                _defaultValueFactory = defaultValueFactory;
            }
            else
            {
                var capturedDefault = inner.Read();
                _defaultValueFactory = () => capturedDefault;
            }
        }

        public IReadOnlyList<IModSettingsBinding> UiRefreshAlsoTreatAsDirty => [_inner];
        public IEnumerable<IModSettingsBinding> ExtraBindingsToMarkDirtyForUi => [_inner];
        public string ModId => _inner.ModId;
        public string DataKey => _inner.DataKey;
        public SaveScope Scope => _inner.Scope;

        public TValue Read()
        {
            return _inner.Read();
        }

        public void Write(TValue value)
        {
            _inner.Write(value);
            _afterWrite(value);
            ModSettingsBindingWriteEvents.NotifyValueWritten(this);
        }

        public TValue CreateDefaultValue()
        {
            return _defaultValueFactory();
        }

        public void Save()
        {
        }
    }
}
