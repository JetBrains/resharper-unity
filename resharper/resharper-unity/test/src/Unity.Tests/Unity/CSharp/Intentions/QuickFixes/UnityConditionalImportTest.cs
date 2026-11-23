using JetBrains.Lifetimes;
using JetBrains.ProjectModel;
using JetBrains.ProjectModel.Properties;
using JetBrains.ProjectModel.Properties.Managed;
using JetBrains.ReSharper.FeaturesTestFramework.Intentions;
using JetBrains.ReSharper.Intentions.QuickFixes;
using JetBrains.ReSharper.Psi;
using JetBrains.ReSharper.Psi.CSharp.CodeStyle;
using JetBrains.ReSharper.Psi.Modules;
using JetBrains.ReSharper.Resources.Shell;
using JetBrains.ReSharper.TestFramework;
using NUnit.Framework;

namespace JetBrains.ReSharper.Plugins.Tests.Unity.CSharp.Intentions.QuickFixes
{
    /// <summary>
    /// RIDER-140667: a 'using' added for a usage inside '#if UNITY_EDITOR' has to be guarded by the same condition, but
    /// only when the imported type really is editor-only. Unity projects normally have no '.Player' project to resolve
    /// the target against, so <c>UnityConditionalImportAvailabilityProvider</c> decides from Unity's own conventions.
    /// </summary>
    [TestUnity]
    public class UnityConditionalImportTest : CSharpQuickFixTestBase<ImportTypeFix>
    {
        protected override string RelativeTestDataPath => @"CSharp\Intentions\QuickFixes\ConditionalImport";

        // these cases are about which symbol the evidence picks, so they take the plain 'Import type' action and leave
        // the scoped variant to UnityConditionalImportScopedTest below, where its own gate is under test
        protected override bool ExpandScopedActions => false;

        // the type lives in UnityEditor.dll, so the import must not be compiled into the player
        [Test, TestSetting(typeof(CSharpUsingSettings), nameof(CSharpUsingSettings.AddImportsUnderUsageConditionalCompilation), true)]
        public void TestEditorTypeInRuntimeFile() { DoNamedTest2(); }

        // UNITY_EDITOR_OSX and its siblings are only ever defined in the editor, next to UNITY_EDITOR, so a branch
        // needing one of them is editor-only just the same
        [Test, TestSetting(typeof(CSharpUsingSettings), nameof(CSharpUsingSettings.AddImportsUnderUsageConditionalCompilation), true)]
        public void TestEditorTypeUnderEditorPlatformCondition() { DoNamedTest2(); }

        // ... whereas this type exists in the player too, guarding its import would break a later unconditional usage
        [Test, TestSetting(typeof(CSharpUsingSettings), nameof(CSharpUsingSettings.AddImportsUnderUsageConditionalCompilation), true)]
        public void TestRuntimeTypeInRuntimeFile() { DoNamedTest2(); }

        // '#if UNITY_ANDROID' says nothing about whether the type exists, and guarding an editor-only import with it
        // would not help anyway, the import would still be compiled into the Android player. The import is left alone
        // and EditorOnlyImportNotGuardedAnalyzer is what reports it.
        [Test, TestSetting(typeof(CSharpUsingSettings), nameof(CSharpUsingSettings.AddImportsUnderUsageConditionalCompilation), true)]
        public void TestEditorTypeUnderUnrelatedCondition() { DoNamedTest2(); }

        // '#if A || B' guarantees neither symbol, so the usage context requires nothing and '#if UNITY_EDITOR || FOO'
        // is no guard at all - the same verdict EditorOnlyImportNotGuardedTests reaches for the same shape on the
        // reporting half, which is the point: the two halves have to agree. This is the only test whose usage context
        // is a disjunction, so it is the only one which reaches PreprocessorCondition.GetRequiredSymbols' empty exit
        [Test, TestSetting(typeof(CSharpUsingSettings), nameof(CSharpUsingSettings.AddImportsUnderUsageConditionalCompilation), true)]
        public void TestEditorTypeUnderOrCondition() { DoNamedTest2(); }

        // ConditionalImportSolutionSettingsProvider turns the setting on for Unity solutions, so the same file is
        // scoped without anybody having asked for it
        [Test] public void TestEditorTypeInRuntimeFileUnityDefault() { DoNamedTest2(); }

        // ... and turning it off again still works, the Unity value is a default rather than a lock
        [Test, TestSetting(typeof(CSharpUsingSettings), nameof(CSharpUsingSettings.AddImportsUnderUsageConditionalCompilation), false)]
        public void TestEditorTypeInRuntimeFileSettingOff() { DoNamedTest2(); }

        // the namespace is written entirely inside '#if FOO', so it is genuinely absent without FOO and the import
        // does need guarding, which nothing but the declarations themselves could have told us
        [Test, TestSetting(typeof(CSharpUsingSettings), nameof(CSharpUsingSettings.AddImportsUnderUsageConditionalCompilation), true)]
        public void TestTypeDeclaredOnlyUnderCondition() { DoNamedTest2(); }

        // an entry with an empty symbol is the ignore list, and it outranks everything we could infer. UnityEditor is
        // the strongest inference we have, so if the list can silence that, it can silence anything.
        [Test,
         TestSetting(typeof(CSharpUsingSettings), nameof(CSharpUsingSettings.AddImportsUnderUsageConditionalCompilation), true),
         TestIndexedSetting(typeof(CSharpUsingSettings), nameof(CSharpUsingSettings.ConditionalCompilationImports), "UnityEditor", "", null)]
        public void TestListSaysNeverGuard() { DoNamedTest2(); }

        // a define of the user's own: nothing can tell whether it gates availability, and narrowing an import to it on
        // no evidence introduces the very bug this prevents - '#if FOO' holds in the editor, so a later usage outside
        // the region looks fine and fails only where FOO is not defined
        [Test, TestSetting(typeof(CSharpUsingSettings), nameof(CSharpUsingSettings.AddImportsUnderUsageConditionalCompilation), true)]
        public void TestGenericConditionalImport() { DoNamedTest2(); }

        // a generic BCL type exists in the player too, so its import is not guarded
        [Test] public void TestBclGenericTypeUnderEditorCondition() { DoNamedTest2(); }
    }

    /// <summary>
    /// The scoped variant, 'Import missing references in file', which is the default Alt+Enter item on an unresolved
    /// reference. It enables the region analysis only for a file with a single import coming, so this fixture must
    /// NOT switch scoped actions off the way the ones above do.
    /// </summary>
    [TestUnity]
    public class UnityConditionalImportScopedTest : CSharpQuickFixTestBase<ImportTypeFix>
    {
        protected override string RelativeTestDataPath => @"CSharp\Intentions\QuickFixes\ConditionalImport";

        // the same file as TestEditorTypeInRuntimeFile, through the default Alt+Enter item instead. 'AssetDatabase.Refresh()'
        // is one import but two unresolved references, and counting the collateral '.Refresh' used to close the gate
        // above - so the shape which dominates real code was the one shape this feature did nothing for.
        [Test, TestSetting(typeof(CSharpUsingSettings), nameof(CSharpUsingSettings.AddImportsUnderUsageConditionalCompilation), true)]
        public void TestScopedEditorTypeInRuntimeFile() { DoNamedTest2(); }

        // 'List<AssetDatabase>' is two imports, not one qualified by the other: the reference name node spans the type
        // argument, so an inner-reference test based on containment rather than qualification would count it as one and
        // scope both imports to the usage. Two imports is exactly what the gate is there to refuse.
        [Test, TestSetting(typeof(CSharpUsingSettings), nameof(CSharpUsingSettings.AddImportsUnderUsageConditionalCompilation), true)]
        public void TestGenericArgumentIsSecondImport() { DoNamedTest2(); }

        // KNOWN GAP, and this gold records it rather than the intent: two distinct missing imports in one file, and
        // neither comes out guarded. The scoped fix refuses region analysis for any file with more than one import
        // coming, because the veto runs after the directive is inserted while positioning happens before it, so the
        // two cannot share a predicate. EditorOnlyImportNotGuardedAnalyzer still reports the unguarded import, so the
        // user is told even though the fix does not act. This test goes red the day a pre-insertion predicate lands
        [Test, TestSetting(typeof(CSharpUsingSettings), nameof(CSharpUsingSettings.AddImportsUnderUsageConditionalCompilation), true)]
        public void TestTwoMissingImportsAreNotGuarded() { DoNamedTest2(); }
    }

    /// <summary>
    /// The same quick fix in a file which is itself editor-only: UNITY_EDITOR holds throughout such a file, so the
    /// '#if' around the usage is redundant and the import stays unconditional.
    /// </summary>
    [TestUnity]
    public class UnityConditionalImportInEditorFolderTest : CSharpQuickFixTestBase<ImportTypeFix>
    {
        protected override string RelativeTestDataPath => @"CSharp\Intentions\QuickFixes\ConditionalImport";

        protected override bool ExpandScopedActions => false;

        // added through its relative path on purpose, the 'Editor' project folder is what is under test
        [Test, TestSetting(typeof(CSharpUsingSettings), nameof(CSharpUsingSettings.AddImportsUnderUsageConditionalCompilation), true)]
        public void TestEditorTypeInEditorFolderFile() { DoTestSolution(@"Editor\EditorTypeInEditorFolderFile.cs"); }
    }

    /// <summary>
    /// Rider can keep a copy of a project file in Miscellaneous Files. That module has no references and no defines, so
    /// it is not a build configuration of the file, and the Unity evidence decides the import.
    /// </summary>
    [TestUnity]
    public class UnityConditionalImportMiscFilesCopyTest : CSharpQuickFixTestBase<ImportTypeFix>
    {
        private const string EditorOnlyDefine = "EDITOR_ONLY";

        protected override string RelativeTestDataPath => @"CSharp\Intentions\QuickFixes\ConditionalImport";

        protected override bool ExpandScopedActions => false;

        // the project defines the symbol and Miscellaneous Files does not
        protected override IProjectProperties FixProjectProperties(IProjectProperties projectProperties, string outputAssemblyName)
        {
            var properties = base.FixProjectProperties(projectProperties, outputAssemblyName);
            if (outputAssemblyName != ProjectName)
                return properties;

            foreach (var configuration in properties.GetActiveConfigurations<IManagedProjectConfiguration>())
            {
                configuration.DefineConstants = string.IsNullOrEmpty(configuration.DefineConstants)
                    ? EditorOnlyDefine
                    : configuration.DefineConstants + ";" + EditorOnlyDefine;
            }

            return properties;
        }

        protected override void BeforeTestStarted(Lifetime lifetime, IProjectFile? projectFile)
        {
            base.BeforeTestStarted(lifetime, projectFile);
            Assert.IsNotNull(projectFile);

            var solution = projectFile.GetSolution();
            var miscFilesProject = (ProjectFolderImpl)solution.MiscFilesProject;
            var properties = solution.GetComponent<ProjectFilePropertiesFactory>()
                .CreateProjectFileProperties(solution.MiscFilesProject.ProjectProperties);

            IProjectFile miscFile;
            using (WriteLockCookie.Create())
                miscFile = miscFilesProject.DoCreateFile(projectFile.Location.Name, projectFile.Location, properties);

            lifetime.OnTermination(() =>
            {
                if (!miscFile.IsValid())
                    return;

                using (WriteLockCookie.Create())
                    ((ProjectItemBase)miscFile).DoRemove();
            });

            // without the copy this test passes whether or not the copy is skipped
            var hasMiscFilesCopy = false;
            foreach (var sharedProjectFile in projectFile.GetSharedProjectFiles())
            {
                foreach (var sourceFile in sharedProjectFile.ToSourceFiles())
                {
                    hasMiscFilesCopy |= sourceFile.PsiModule.IsMiscFilesProjectModule();
                }
            }

            Assert.IsTrue(hasMiscFilesCopy, "The test file has no copy in Miscellaneous Files");
        }

        // the copy resolves no type, so as a configuration it would guard every import under a project define
        [Test] public void TestRuntimeTypeInFileWithMiscFilesCopy() { DoNamedTest2(); }
    }
}
