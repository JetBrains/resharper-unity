using System.Collections.Generic;
using JetBrains.Annotations;
using JetBrains.Application.Settings;
using JetBrains.Application.Threading;
using JetBrains.Application.UI.Options;
using JetBrains.Application.UI.Options.OptionsDialog;
using JetBrains.IDE.UI;
using JetBrains.IDE.UI.Extensions;
using JetBrains.IDE.UI.Options;
using JetBrains.Lifetimes;
using JetBrains.ReSharper.Plugins.Unity.Resources;
using JetBrains.ReSharper.Plugins.Unity.Resources.Icons;
using JetBrains.ReSharper.Psi.CSharp.CodeStyle;
using JetBrains.Rider.Model.UIAutomation;
using JetBrains.Threading;

namespace JetBrains.ReSharper.Plugins.Unity.Core.Application.UI.Options
{
  /// <summary>
  /// The list of imports which need a conditional compilation symbol, mapping the imported name to the symbol.
  /// Entries are written from the Alt+Enter menu as people answer for their own defines, so without a page like this
  /// they accumulate answers with no way to review them, and a "never guard this" entry is silent by definition.
  /// </summary>
  public class ConditionalImportsModel : BeTreeGridExtensions.DictionaryModel<string, string>.FromIndexed
  {
    public ConditionalImportsModel(
      Lifetime lifetime, [NotNull] GroupingEventHosts hosts, [NotNull] IContextBoundSettingsStore smartContext
    ) : base(lifetime, hosts, smartContext,
      smartContext.Schema.GetIndexedEntry((CSharpUsingSettings x) => x.ConditionalCompilationImports))
    {
    }

    public override Entry GetNewEntry() => new(myLifetime, mySaveRequested.Incoming, string.Empty, string.Empty);
  }

  // The settings this page edits live in shared C# code, because the insertion path which reads them does - but every
  // evidence source which answers without asking the user is Unity's, so the page is nested under Unity Engine rather
  // than sitting among the general C# pages. Nesting is presentation only: the plugin is bundled in Rider always, so
  // this page is still reachable in a plain C# solution, which is deliberate - the feature works there once the box is
  // ticked (see the plain-C# ImportTypeNonScopedTest fixture).
  [OptionsPage(PID,
    "Conditional Imports",
    typeof(LogoIcons.Unity),
    ParentId = UnityOptionsPage.PID,
    NestingType = OptionPageNestingType.Child,
    NameResourceType = typeof(Strings),
    NameResourceName = nameof(Strings.ConditionalImportsOptionPageTitle))]
  public class ConditionalImportsPage : BeSimpleOptionsPage
  {
    public const string PID = "ConditionalImportsPage";

    public ConditionalImportsPage(
      Lifetime lifetime,
      IconHostBase iconHost,
      IThreading threading,
      OptionsPageContext optionsPageContext,
      OptionsSettingsSmartContext optionsSettingsSmartContext)
      : base(lifetime, optionsPageContext, optionsSettingsSmartContext)
    {
      // this page is the only place either setting is edited. They were briefly repeated on the C# code style page,
      // where they are stored, and that read as two settings rather than one shown twice - so the rows came out and
      // the storage stayed. Neither is gated on the other: asking governs the remember/ignore actions on the
      // analyzer's Alt+Enter menu, which report an import already in the file and so run whether or not new imports
      // are being scoped
      AddBoolOption(CSharpUsingSettingsAccessor.AddImportsUnderUsageConditionalCompilation,
        Strings.ScopeANewImportToTheConditionOfItsUsage_BoolOption_Text);

      AddBoolOption(CSharpUsingSettingsAccessor.AskAboutConditionalCompilationImports,
        Strings.AskWhichSymbolANewImportNeeds_BoolOption_Text);

      AddHeader(Strings.ConditionalCompilation_Header_Text);

      var model = new ConditionalImportsModel(lifetime, threading.GroupingEvents, OptionsSettingsSmartContext);
      var list = model.SelectedEntry.GetBeSingleSelectionListWithToolbar(
          model.Entries,
          lifetime,
          (entryLt, line, _) => new List<BeControl>
          {
            line.Name.GetBeTextBox(entryLt),
            line.Value.GetBeTextBox(entryLt)
          },
          iconHost,
          new[]
          {
            $"{Strings.ImportedNamespaceOrType_ColumnHeader_Text},*",
            $"{Strings.RequiredSymbol_ColumnHeader_Text},*"
          })
        .AddButtonWithListAction(BeListAddAction.ADD, _ => model.GetNewEntry())
        .AddButtonWithListAction<ConditionalImportsModel.Entry>(BeListAction.REMOVE, _ => model.RemoveSelectedEntry());

      var grid = BeControls.GetGrid();
      grid.AddElement(BeControls.BeLabel(Strings.GuardTheFollowingImportsWith_Text, wrap: true));
      grid.AddElement(list, size: BeSizingType.Fill);
      grid.AddElement(BeControls.BeLabel(Strings.AnEmptyRequiredSymbolMeansNeverGuard_Text, wrap: true));

      AddControl(grid, isStar: true);
    }
  }
}
