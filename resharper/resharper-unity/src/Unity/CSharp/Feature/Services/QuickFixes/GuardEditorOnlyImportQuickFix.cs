using JetBrains.Application.Progress;
using JetBrains.ProjectModel;
using JetBrains.ReSharper.Feature.Services.BulbActions;
using JetBrains.ReSharper.Feature.Services.QuickFixes;
using JetBrains.ReSharper.Plugins.Unity.Core.Feature.Services.QuickFixes;
using JetBrains.ReSharper.Plugins.Unity.CSharp.Daemon.Errors;
using JetBrains.ReSharper.Plugins.Unity.Resources;
using JetBrains.ReSharper.Psi.CSharp;
using JetBrains.ReSharper.Psi.CSharp.Parsing;
using JetBrains.ReSharper.Psi.CSharp.Tree;
using JetBrains.ReSharper.Psi.ExtensionsAPI;
using JetBrains.ReSharper.Psi.ExtensionsAPI.Tree;
using JetBrains.ReSharper.Psi.Tree;
using JetBrains.ReSharper.Resources.Shell;

namespace JetBrains.ReSharper.Plugins.Unity.CSharp.Feature.Services.QuickFixes
{
    /// <summary>
    /// Surrounds an import with the conditional compilation directive it needs, so that it is not compiled where the
    /// imported name does not exist.
    /// </summary>
    [QuickFix]
    public class GuardEditorOnlyImportQuickFix : UnityScopedQuickFixBase
    {
        private readonly IUsingDirective myUsingDirective;
        private readonly string myRequiredSymbol;

        public GuardEditorOnlyImportQuickFix(EditorOnlyImportNotGuardedWarning warning)
        {
            myUsingDirective = warning.UsingDirective;
            myRequiredSymbol = warning.RequiredSymbol;
        }

        protected override IBulbActionCommand ExecutePsiTransaction(ISolution solution, IProgressIndicator progress)
        {
            Guard(myUsingDirective, myRequiredSymbol);
            return null;
        }

        /// <summary>
        /// Surrounds the directive with '#if symbol' / '#endif'. Shared with the action which also remembers the answer.
        /// </summary>
        public static void Guard(IUsingDirective usingDirective, string requiredSymbol)
        {
            using (WriteLockCookie.Create())
            using (new DisableCodeFormatter())
            {
                var factory = CSharpElementFactory.GetInstance(usingDirective);

                LowLevelModificationUtil.AddChildBefore(usingDirective,
                    factory.CreatePreprocessorDirectiveAsIs("#if " + requiredSymbol),
                    CSharpTokenType.NEW_LINE.CreateLeafElement());

                LowLevelModificationUtil.AddChildAfter(usingDirective,
                    CSharpTokenType.NEW_LINE.CreateLeafElement(),
                    factory.CreatePreprocessorDirectiveAsIs("#endif"));
            }
        }

        public override string Text => string.Format(Strings.GuardEditorOnlyImport, myRequiredSymbol);
        protected override ITreeNode TryGetContextTreeNode() => myUsingDirective;
    }
}
