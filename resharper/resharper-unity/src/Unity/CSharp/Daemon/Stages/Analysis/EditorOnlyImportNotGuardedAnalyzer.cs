#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using JetBrains.Application.Parts;
using JetBrains.ReSharper.Feature.Services.Daemon;
using JetBrains.ReSharper.Plugins.Unity.CSharp.Daemon.Errors;
using JetBrains.ReSharper.Plugins.Unity.CSharp.Psi.Util;
using JetBrains.ReSharper.Psi;
using JetBrains.ReSharper.Psi.CSharp.Impl;
using JetBrains.ReSharper.Psi.CSharp.Tree;
using JetBrains.ReSharper.Psi.CSharp.Util;
using JetBrains.Util;

namespace JetBrains.ReSharper.Plugins.Unity.CSharp.Daemon.Stages.Analysis
{
    /// <summary>
    /// RIDER-140667: an unguarded import of something which does not exist in every configuration does not compile
    /// everywhere - 'using UnityEditor;' in a runtime assembly is CS0246 in the player. Analysing the file in the
    /// editor configuration cannot see it, which is why it usually shows up only in a Unity build.
    ///
    /// Which symbol an import needs comes from the user's recorded answers, falling back to Unity's own conventions.
    /// </summary>
    [ElementProblemAnalyzer(Instantiation.DemandAnyThreadSafe, typeof(IUsingDirective),
        HighlightingTypes = new[] { typeof(EditorOnlyImportNotGuardedWarning) })]
    public class EditorOnlyImportNotGuardedAnalyzer : ElementProblemAnalyzer<IUsingDirective>
    {
        protected override void Run(IUsingDirective element, ElementProblemAnalyzerData data, IHighlightingConsumer consumer)
        {
            // a global directive's usages are project-wide, so a sweep of this file proves nothing about what a guard
            // would compile away. UsingUtil.ResolveNewImportRegionCondition refuses one for the same reason
            if (element.IsGlobal)
                return;

            var sourceFile = element.GetSourceFile();
            var project = sourceFile.ToProjectFile()?.GetProject();
            if (project == null || !UnityEditorOnlyImportUtil.IsUnityProject(project))
                return;

            var importedName = UnityEditorOnlyImportUtil.GetImportedSymbolQualifiedName(element);
            if (string.IsNullOrEmpty(importedName))
                return;

            var requiredSymbols = GetRequiredSymbols(element, sourceFile, importedName!, data);
            if (requiredSymbols.Count == 0)
                return;

            // the symbols are required together, so the import is only safe once every one is guaranteed
            if (requiredSymbols.All(symbol => UnityEditorOnlyImportUtil.IsGuardedBy(element, symbol)))
                return;

            // ordered so the message and the guard the fix writes do not depend on set iteration order
            var condition = string.Join(" && ", requiredSymbols.OrderBy(symbol => symbol, StringComparer.Ordinal));

            // ... but only report it if the guard we are about to recommend leaves the file compiling. Another type
            // from the same namespace used outside the condition resolves through this very directive, so guarding
            // would compile that usage away - and here the IDE is the one proposing the change. UsingUtil owns the
            // predicate because PreprocessorCondition and its parser are out of this plugin's reach
            if (!UsingUtil.CanGuardImportUnderCondition(element, condition))
                return;

            consumer.AddHighlighting(new EditorOnlyImportNotGuardedWarning(element, importedName!, condition));
        }

        /// <summary>
        /// The conditional compilation symbols this import needs, all of them together. Empty when nothing says it
        /// needs any.
        /// </summary>
        private static IReadOnlyCollection<string> GetRequiredSymbols(
            IUsingDirective element, IPsiSourceFile? sourceFile, string importedName, ElementProblemAnalyzerData data)
        {
            // what the user answered about this very import wins, including "leave it alone", which is an empty list
            var fromSettings = ConditionalImportDefinesUtil.GetRequiredSymbols(data.SettingsStore, importedName);
            if (fromSettings.Count > 0)
                return UnityEditorOnlyImportUtil.ExceptGuaranteedByFile(fromSettings, sourceFile);

            if (ConditionalImportDefinesUtil.HasAnswer(data.SettingsStore, importedName))
                return EmptyList<string>.Instance;

            // below the recorded answer is evidence Unity provides, which the insertion path weighs through this call
            return UnityEditorOnlyImportUtil.GetSymbolsRequiredByImport(importedName, element);
        }
    }
}
