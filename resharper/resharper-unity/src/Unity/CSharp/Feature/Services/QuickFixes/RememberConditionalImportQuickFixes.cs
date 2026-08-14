#nullable enable

using System;
using JetBrains.Application.Progress;
using JetBrains.ProjectModel;
using JetBrains.ReSharper.Feature.Services.QuickFixes;
using JetBrains.ReSharper.Plugins.Unity.CSharp.Daemon.Errors;
using JetBrains.ReSharper.Plugins.Unity.Resources;
using JetBrains.ReSharper.Psi;
using JetBrains.ReSharper.Psi.CSharp.CodeStyle;
using JetBrains.ReSharper.Psi.CSharp.Tree;
using JetBrains.ReSharper.Psi.CSharp.Util;
using JetBrains.TextControl;
using JetBrains.Util;

namespace JetBrains.ReSharper.Plugins.Unity.CSharp.Feature.Services.QuickFixes
{
    /// <summary>
    /// Guards the import and records the answer, so every later import of the same name is guarded as it is added and
    /// this one is never asked about again. This is how the list gets filled in: at the moment the user knows the
    /// answer, rather than by sending them to a settings page in advance.
    /// </summary>
    [QuickFix]
    public class AlwaysGuardImportQuickFix : QuickFixBase
    {
        private readonly IUsingDirective myUsingDirective;
        private readonly string myImportedName;
        private readonly string myRequiredSymbol;

        public AlwaysGuardImportQuickFix(EditorOnlyImportNotGuardedWarning warning)
        {
            myUsingDirective = warning.UsingDirective;
            myImportedName = warning.ImportedName;
            myRequiredSymbol = warning.RequiredSymbol;
        }

        protected override Action<ITextControl>? ExecutePsiTransaction(ISolution solution, IProgressIndicator progress)
        {
            ConditionalImportDefinesUtil.SetRequiredSymbol(solution.GetSettingsStore(), myImportedName, myRequiredSymbol);
            GuardEditorOnlyImportQuickFix.Guard(myUsingDirective, myRequiredSymbol);
            return null;
        }

        public override string Text => string.Format(Strings.AlwaysGuardImport, myImportedName, myRequiredSymbol);

        /// <summary>
        /// Hidden once the answer is recorded. You cannot record an answer you have already recorded, and offering it
        /// anyway is not merely redundant: taking it rewrites the stored value with what the analyzer reported
        /// <em>here</em>, which <c>ExceptGuaranteedByFile</c> narrows in an editor folder - so a stored
        /// 'FEATURE_A &amp;&amp; UNITY_EDITOR' silently comes back as 'FEATURE_A' and every later runtime file stops
        /// demanding the editor symbol. The narrowing is only reachable through this offer, so gating it here closes
        /// both. Changing a recorded answer is the settings page's job; 'never guard' stays available because it
        /// genuinely changes the answer rather than rewriting it.
        /// </summary>
        public override bool IsAvailable(IUserDataHolder cache) =>
            RememberConditionalImportUtil.IsAskingEnabled(myUsingDirective) &&
            !RememberConditionalImportUtil.HasRecordedAnswer(myUsingDirective, myImportedName);
    }

    /// <summary>
    /// The opposite answer: leave this import alone from now on. Recorded as an empty symbol, which is what the ignore
    /// list is, so the import is neither guarded on insertion nor reported here again.
    /// </summary>
    [QuickFix]
    public class NeverGuardImportQuickFix : QuickFixBase
    {
        private readonly IUsingDirective myUsingDirective;
        private readonly string myImportedName;

        public NeverGuardImportQuickFix(EditorOnlyImportNotGuardedWarning warning)
        {
            myUsingDirective = warning.UsingDirective;
            myImportedName = warning.ImportedName;
        }

        protected override Action<ITextControl>? ExecutePsiTransaction(ISolution solution, IProgressIndicator progress)
        {
            ConditionalImportDefinesUtil.SetRequiredSymbol(solution.GetSettingsStore(), myImportedName, string.Empty);
            return null;
        }

        public override string Text => string.Format(Strings.NeverGuardImport, myImportedName);

        public override bool IsAvailable(IUserDataHolder cache) => RememberConditionalImportUtil.IsAskingEnabled(myUsingDirective);
    }

    internal static class RememberConditionalImportUtil
    {
        /// <summary>
        /// Recording an answer is itself a question being asked, so the setting which governs asking hides both actions.
        /// The plain 'guard it here' fix stays available either way.
        /// </summary>
        public static bool IsAskingEnabled(IUsingDirective usingDirective)
        {
            if (!usingDirective.IsValid())
                return false;

            return usingDirective.GetPsiModule().GetSolution().GetSettingsStore()
                .GetValue(CSharpUsingSettingsAccessor.AskAboutConditionalCompilationImports);
        }

        /// <summary>
        /// Whether this import already has a recorded answer, either way - a required symbol or the empty "never guard"
        /// entry. Read through the solution's own settings store rather than the analyzer's, because the actions run
        /// after the highlighting that produced them and the list may have been written since.
        /// </summary>
        public static bool HasRecordedAnswer(IUsingDirective usingDirective, string importedName)
        {
            if (!usingDirective.IsValid())
                return false;

            return ConditionalImportDefinesUtil.HasAnswer(
                usingDirective.GetPsiModule().GetSolution().GetSettingsStore(), importedName);
        }
    }
}
