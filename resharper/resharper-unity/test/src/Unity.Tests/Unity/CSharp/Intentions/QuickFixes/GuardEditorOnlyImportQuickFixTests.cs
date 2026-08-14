using JetBrains.ReSharper.FeaturesTestFramework.Intentions;
using JetBrains.ReSharper.Plugins.Unity.CSharp.Feature.Services.QuickFixes;
using NUnit.Framework;

namespace JetBrains.ReSharper.Plugins.Tests.Unity.CSharp.Intentions.QuickFixes
{
    [TestUnity]
    public class GuardEditorOnlyImportQuickFixTests : CSharpQuickFixTestBase<GuardEditorOnlyImportQuickFix>
    {
        protected override string RelativeTestDataPath => @"CSharp\Intentions\QuickFixes\GuardEditorOnlyImport";

        protected override bool ExpandScopedActions => false;

        [Test] public void TestGuardImport() { DoNamedTest2(); }
    }
}
