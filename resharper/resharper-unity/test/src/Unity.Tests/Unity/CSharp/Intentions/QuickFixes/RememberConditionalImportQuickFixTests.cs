using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using JetBrains.Application.Settings;
using JetBrains.Lifetimes;
using JetBrains.ProjectModel;
using JetBrains.ReSharper.Feature.Services.QuickFixes;
using JetBrains.ReSharper.Feature.Services.Util;
using JetBrains.ReSharper.FeaturesTestFramework.Intentions;
using JetBrains.ReSharper.Plugins.Unity.CSharp.Feature.Services.QuickFixes;
using JetBrains.ReSharper.Psi.CSharp.CodeStyle;
using JetBrains.ReSharper.TestFramework;
using JetBrains.TextControl;
using NUnit.Framework;

namespace JetBrains.ReSharper.Plugins.Tests.Unity.CSharp.Intentions.QuickFixes
{
    /// <summary>
    /// The "remember it" half of the feature writes an entry into <c>CSharpUsingSettings.ConditionalCompilationImports</c>
    /// and changes nothing else, so nothing in a document gold can see it. These fixtures dump the recorded answers
    /// underneath the document, which makes the one genuinely unpinned link observable: what the quick fix chooses to
    /// store, and under which name.
    ///
    /// The write escapes <c>ChangeSettingsTemporarily</c> - it goes through <c>solution.GetSettingsStore()</c>, which
    /// that cookie does not cover - so a test which writes and walks away silences the neighbours it shares a module
    /// with. This is measured, not suspected: an earlier experiment left the fixture at 4 failed / 27 passed with such
    /// a test present and 29 passed / 1 failed without it. Hence the explicit forget in <see cref="DoTest" />; do not
    /// remove it, and do not add a writing test to a fixture which lacks it.
    /// </summary>
    public abstract class RememberConditionalImportTestBase<TQuickFix> : CSharpQuickFixTestBase<TQuickFix>
        where TQuickFix : IQuickFix
    {
        protected override string RelativeTestDataPath => @"CSharp\Intentions\QuickFixes\RememberConditionalImport";

        // these fixes act on one directive, so the scoped variants are somebody else's test
        protected override bool ExpandScopedActions => false;

        protected override void DoTest(Lifetime lifetime, IProject testProject)
        {
            try
            {
                base.DoTest(lifetime, testProject);
            }
            finally
            {
                ForgetRecordedAnswers();
            }
        }

        protected override void DumpTextControl(ITextControl textControl, TextWriter writer, TextMarkersSet markersSet)
        {
            base.DumpTextControl(textControl, writer, markersSet);

            writer.WriteLine();
            writer.WriteLine("---- recorded answers ----");

            var recorded = ReadRecordedAnswers();
            if (recorded.Count == 0)
                writer.WriteLine("(none)");

            foreach (var answer in recorded)
                writer.WriteLine($"{answer.Key} -> '{answer.Value}'");
        }

        private List<KeyValuePair<string, string>> ReadRecordedAnswers()
        {
            return Solution.GetSettingsStore()
                .EnumIndexedEntries(CSharpUsingSettingsAccessor.ConditionalCompilationImports)
                .OrderBy(answer => answer.Key, StringComparer.Ordinal)
                .ToList();
        }

        private void ForgetRecordedAnswers()
        {
            var settingsStore = Solution.GetSettingsStore();

            foreach (var importedName in ReadRecordedAnswers().Select(answer => answer.Key))
                settingsStore.RemoveIndexedValue(CSharpUsingSettingsAccessor.ConditionalCompilationImports, importedName);
        }
    }

    /// <summary>
    /// "Guard with '#if X' and remember it for Foo". The read side of the list is already pinned by
    /// <c>EditorOnlyImportNotGuardedTests</c>, but every one of those tests hand-writes the entry with
    /// <c>[TestIndexedSetting]</c>. These are the tests which say the product writes the same thing.
    /// </summary>
    [TestUnity]
    public class AlwaysGuardImportQuickFixTests : RememberConditionalImportTestBase<AlwaysGuardImportQuickFix>
    {
        [Test] public void TestRememberSingleSymbol() { DoNamedTest2(); }

        // recording an answer is itself a question being asked, so the setting which governs asking has to hide the
        // action outright. Nothing else pins AskAboutConditionalCompilationImports at all, and its other consumer
        // was wrong until 2026-08-13: the C# code style page greyed this very control out on a dependency which
        // does not hold, so the setting has a history of being wired to the wrong thing
        [Test, TestSetting(typeof(CSharpUsingSettings), nameof(CSharpUsingSettings.AskAboutConditionalCompilationImports), false)]
        public void TestAskingDisabledHidesAlwaysGuard() { DoNamedTest2(); }

        // the conjunction is the part worth pinning: it is stored as one opaque string and read back by splitting on
        // "&&", so this is the test which says TestListEntryWithTwoSymbols' hand-written "FEATURE_A && FEATURE_B" is
        // the format the quick fix actually produces
        [Test] public void TestRememberConjunction() { DoNamedTest2(); }

        // An answer already recorded hides the action, and this is the shape which makes that matter rather than
        // merely tidy. Every other write-path test starts from an empty list, so 'fromSettings' is empty and the
        // analyzer's settings branch is never taken. Here it is: with an answer recorded AND the file in an editor
        // folder, the analyzer narrows what it reports - ExceptGuaranteedByFile drops UNITY_EDITOR because the folder
        // guarantees it, which is right for the message - and AlwaysGuardImportQuickFix used to store
        // warning.RequiredSymbol verbatim. Seen before the gate: a stored 'FEATURE_A && UNITY_EDITOR' came back as
        // 'FEATURE_A', so every later runtime file importing PlainLib stopped demanding the editor symbol. The guard
        // written into the document was correct throughout, which is why only the recorded-answers dump can see it.
        [Test, TestIndexedSetting(typeof(CSharpUsingSettings), nameof(CSharpUsingSettings.ConditionalCompilationImports),
            "PlainLib", "FEATURE_A && UNITY_EDITOR", null)]
        public void TestRecordedAnswerHidesAlwaysGuardInEditorFolder() =>
            DoTestSolution(@"Editor\RecordedAnswerHidesAlwaysGuardInEditorFolder.cs");
    }

    /// <summary>
    /// "Never guard Foo", whose whole effect is the settings entry - the document is untouched, so without the dump
    /// its gold would be indistinguishable from the fix doing nothing at all.
    /// </summary>
    [TestUnity]
    public class NeverGuardImportQuickFixTests : RememberConditionalImportTestBase<NeverGuardImportQuickFix>
    {
        // the empty value is the ignore list, which is what TestEditorOnlyImportIgnored hand-writes on the read side
        [Test] public void TestNeverGuardWritesTheIgnoreEntry() { DoNamedTest2(); }

        // ... and the same gate on the other action, because the two carry their own IsAvailable overrides and one
        // of them could lose the check without the other noticing
        [Test, TestSetting(typeof(CSharpUsingSettings), nameof(CSharpUsingSettings.AskAboutConditionalCompilationImports), false)]
        public void TestAskingDisabledHidesNeverGuard() { DoNamedTest2(); }
    }
}
