#nullable enable

using JetBrains.Application.Parts;
using JetBrains.Application.UI.Options;
using JetBrains.Application.UI.Options.OptionsDialog;
using JetBrains.IDE.UI.Extensions;
using JetBrains.Lifetimes;
using JetBrains.ReSharper.Plugins.Unity.Rider.Resources;
using JetBrains.Rider.Backend.Features.Settings.OptionsPage.CSharpFileLayout;
using JetBrains.Rider.Model;
using JetBrains.Rider.Model.UIAutomation;
using JetBrains.ViewModels.UI.Extensions;
using JetBrains.ViewModels.UI.Extensions.Properties;

namespace JetBrains.ReSharper.Plugins.Unity.Rider.Integration.CSharp.Feature.Settings
{
    [OptionsComponent(Instantiation.DemandAnyThreadSafe)]
    public class UnityFileLayoutPageTab : IFileLayoutPageTab
    {
        private readonly RdLanguage myFileLayoutLanguage = new("XML");

        private const string DummyFileName = "Dummy.filelayout";

        public string Title => "Unity";

        public BeControl Create(Lifetime lifetime, OptionsPageContext optionsPageContext,
                                OptionsSettingsSmartContext optionsSettingsSmartContext)
        {
            var fileLayoutSettings = new AdditionalFileLayoutSettingsHelper(lifetime, optionsSettingsSmartContext);
            var textControl = BeControls.GetLanguageTextControl(null, fileLayoutSettings.Text, lifetime, false, myFileLayoutLanguage, DummyFileName, true);
            var toolbar = BeControls.GetToolbar(textControl);

            var emptyPatternItem = BeControls.GetButton(Strings.UnityFileLayoutPageTab_Create_Empty, lifetime, () => fileLayoutSettings.LoadDefaultPattern(DefaultPatternKind.Empty));
            var defaultPatternWithoutRegionsItem = BeControls.GetButton(Strings.UnityFileLayoutPageTab_Create_Default, lifetime, () => fileLayoutSettings.LoadDefaultPattern(DefaultPatternKind.WithoutRegions));
            var defaultPatternWithRegionsItem = BeControls.GetButton(Strings.UnityFileLayoutPageTab_Create_Default_with_regions, lifetime, () => fileLayoutSettings.LoadDefaultPattern(DefaultPatternKind.WithRegions));
            toolbar.AddItem(Strings.UnityFileLayoutPageTab_Create_Load_patterns_.GetBeLabel());
            toolbar.AddItem(emptyPatternItem);
            toolbar.AddItem(defaultPatternWithoutRegionsItem);
            toolbar.AddItem(defaultPatternWithRegionsItem);

            var grid = BeControls.GetGrid();
            grid.AddElement(toolbar, BeSizingType.Fill);

            var margin = BeMargins.Create(5, 1, 5, 1);
            return grid.WithMargin(margin);
        }
    }
}
