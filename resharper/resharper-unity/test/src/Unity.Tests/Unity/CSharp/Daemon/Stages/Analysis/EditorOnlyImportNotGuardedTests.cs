using JetBrains.ReSharper.Plugins.Unity.CSharp.Daemon.Errors;
using JetBrains.ReSharper.Psi.CSharp.CodeStyle;
using JetBrains.ReSharper.TestFramework;
using NUnit.Framework;

namespace JetBrains.ReSharper.Plugins.Tests.Unity.CSharp.Daemon.Stages.Analysis
{
    [TestUnity]
    public class EditorOnlyImportNotGuardedTests : CSharpHighlightingTestBase<EditorOnlyImportNotGuardedWarning>
    {
        protected override string RelativeTestDataPath => @"CSharp\Daemon\Stages\Analysis";

        // RIDER-140667: 'using UnityEditor;' in a runtime assembly does not compile in the player
        [Test] public void TestEditorOnlyImportNotGuarded() { DoNamedTest2(); }

        [Test] public void TestEditorOnlyImportGuarded() { DoNamedTest2(); }

        // '#if UNITY_EDITOR_OSX' only ever holds in the editor, so it guards just as well
        [Test] public void TestEditorOnlyImportGuardedByPlatform() { DoNamedTest2(); }

        // ... but 'UNITY_EDITOR_' is not a reserved prefix, so a user define starting with it guards nothing
        [Test] public void TestEditorOnlyImportUnderUserDefineWithEditorPrefix() { DoNamedTest2(); }

        // not reported: a second usage sits outside the guard, so the fix would break the editor build too
        [Test] public void TestEditorOnlyImportUsedOutsideTheGuard() { DoNamedTest2(); }

        // the worst case the feature exists for: an editor-only import in a branch only the player compiles
        [Test] public void TestEditorOnlyImportInElseBranch() { DoNamedTest2(); }

        [Test] public void TestEditorOnlyImportInElifBranch() { DoNamedTest2(); }

        [Test] public void TestEditorOnlyImportNestedGuard() { DoNamedTest2(); }

        // reported on purpose: 'A || B' guarantees A only when B does, and we cannot tell whether FOO is editor-only
        [Test] public void TestEditorOnlyImportUnderOrCondition() { DoNamedTest2(); }

        // '&&' is the generous half of the rule: everything joined by it has to hold, so one operand supplying the
        // symbol is enough and the spare FOO changes nothing. What no other '&&' case here has is a guard naming
        // *more* than the import needs - in every one of them the guard's symbols are exactly the required ones - so
        // this is the one which refuses a rule demanding the two sets match
        [Test] public void TestImportGuardedByAndWithSpareOperand() { DoNamedTest2(); }

        // a negated condition guarantees nothing, and '!UNITY_EDITOR' is the case where the symbol is right there in
        // the text - anything matching on the name rather than on what the branch implies calls this guarded
        [Test] public void TestEditorOnlyImportUnderNegatedCondition() { DoNamedTest2(); }

        // parentheses are transparent, and these two are a pair: the arm has to recurse into its operand rather than
        // wave the condition through, so the same shape has to come out guarded here ...
        [Test] public void TestEditorOnlyImportUnderParenthesizedGuard() { DoNamedTest2(); }

        // ... and reported here, where what is inside the parentheses is the '||' the fixture already refuses
        [Test] public void TestEditorOnlyImportUnderParenthesizedOrCondition() { DoNamedTest2(); }

        // parentheses under a conjunction: the '||' operand supplies nothing, the bare one supplies everything
        [Test] public void TestImportGuardedByParenthesizedOrAndEditor() { DoNamedTest2(); }

        // an '#elif' branch is not the '#if' one, and the '#if' here is the guard itself: forgetting to drop the
        // original condition when the branch changes makes this look guarded by a UNITY_EDITOR which is false in it.
        // TestEditorOnlyImportInElifBranch cannot show that - it reaches the same verdict either way
        [Test] public void TestEditorOnlyImportInNonImplyingElifBranch() { DoNamedTest2(); }

        // nested '#if's, so both symbols are required together and naming one writes a guard which still fails
        [Test] public void TestImportNeedsTwoSymbols() { DoNamedTest2(); }

        [Test] public void TestImportGuardedByBothSymbols() { DoNamedTest2(); }

        // the conjunction has to survive the round trip; stored opaquely, "A && B" never matched a symbol name
        [Test, TestIndexedSetting(typeof(CSharpUsingSettings), nameof(CSharpUsingSettings.ConditionalCompilationImports), "PlainLib", "FEATURE_A && FEATURE_B", null)]
        public void TestListEntryWithTwoSymbols() { DoNamedTest2(); }

        [Test, TestIndexedSetting(typeof(CSharpUsingSettings), nameof(CSharpUsingSettings.ConditionalCompilationImports), "PlainLib", "FEATURE_A && FEATURE_B", null)]
        public void TestListEntryWithTwoSymbolsPartlyGuarded() { DoNamedTest2(); }

        [Test] public void TestRuntimeImportNotReported() { DoNamedTest2(); }

        // the entry the "Never guard" action writes: one entry stops both the guarding and the reporting
        [Test, TestIndexedSetting(typeof(CSharpUsingSettings), nameof(CSharpUsingSettings.ConditionalCompilationImports), "UnityEditor", "", null)]
        public void TestEditorOnlyImportIgnored() { DoNamedTest2(); }

        // Unity lower-cases the script path, so 'editor' is an editor folder too - added by relative path for that
        [Test] public void TestEditorOnlyImportInLowerCaseEditorFolder() { DoTestSolution(@"editor\EditorOnlyImportInLowerCaseEditorFolder.cs"); }

        // an alias and a 'using static' name a type, read off a different part of the tree; the alias to a runtime
        // type below them must stay unreported
        [Test] public void TestEditorOnlyImportThroughAliasAndStatic() { DoNamedTest2(); }

        // a recorded answer is free text: a condition which does not parse proves nothing, so it fails closed
        [Test, TestIndexedSetting(typeof(CSharpUsingSettings), nameof(CSharpUsingSettings.ConditionalCompilationImports), "UnityEditor", "(((", null)]
        public void TestEditorOnlyImportWithMalformedAnswer() { DoNamedTest2(); }

        // the namespace is declared only in an 'Editor' folder
        [Test] public void TestImportFromEditorFolder() { DoNamedTest2(@"editor\EditorTools.cs"); }

        // ... and here also outside it, so the player has it too
        [Test] public void TestImportFromEditorFolderAlsoDeclaredOutside() { DoNamedTest2(@"editor\EditorTools.cs"); }

        // both files declare the namespace under '#if FOO'
        [Test] public void TestImportDeclaredUnderConditionInTwoFiles() { DoNamedTest2("FooLibUnderCondition.cs"); }

        // ... and here one of them declares it without a condition
        [Test] public void TestImportDeclaredUnconditionallyInOneOfTwoFiles() { DoNamedTest2("FooLibUnderCondition.cs"); }

        [Test] public void TestImportFromConstrainedAsmDef() { DoAsmDefTest("FeatureLib", "FeatureLib.asmdef"); }

        [Test] public void TestImportFromConstrainedAsmDefGuarded() { DoAsmDefTest("FeatureLib", "FeatureLib.asmdef"); }

        // the constraints of the file's own assembly hold wherever the file compiles
        [Test, TestProjectName("FeatureLib")]
        public void TestImportFromOwnConstrainedAsmDef() { DoNamedTest2("FeatureLib.asmdef", "FeatureLib.cs"); }

        // '!FEATURE_X' and 'FEATURE_A || FEATURE_B' name no symbol a guard could use
        [Test]
        public void TestImportFromAsmDefWithoutPositiveSymbol() { DoAsmDefTest("FeatureLib", "FeatureLibWithoutPositiveSymbol.asmdef"); }

        // a '.Player' project takes the constraints of the .asmdef without the suffix
        [Test] public void TestImportFromPlayerProjectOfConstrainedAsmDef() { DoAsmDefTest("FeatureLib.Player", "FeatureLib.asmdef"); }

        // the test file is in the first project, which references the second project with the .asmdef. The cache
        // finds the .asmdef by project name, so the second project gets the name the test gives
        private void DoAsmDefTest(string libraryProjectName, string asmDefFile)
        {
            var oldName = SecondProjectName;
            SecondProjectName = libraryProjectName;
            try
            {
                DoTestSolution([TestName2, SecondProjectGuid.ToString()], [asmDefFile, "FeatureLib.cs"]);
            }
            finally
            {
                SecondProjectName = oldName;
            }
        }
    }
}
