#nullable enable
using System.Collections.Generic;
using JetBrains.Application.Parts;
using JetBrains.ProjectModel;
using JetBrains.ReSharper.Psi;
using JetBrains.ReSharper.Psi.CSharp.Util;
using JetBrains.ReSharper.Psi.Tree;

namespace JetBrains.ReSharper.Plugins.Unity.CSharp.Psi.Util;

/// <summary>
/// Tells whether a type imported from inside '#if UNITY_EDITOR' is editor-only, so that its 'using' directive has to be
/// guarded by the very same condition. It decides nothing itself: the evidence is
/// <see cref="UnityEditorOnlyImportUtil.GetSymbolsRequiredByImport" />, the very same call the inspection which reports
/// imports already in the file makes, so the two cannot drift apart and have the IDE contradict itself.
///
/// The rules are deliberately biased towards saying "available": a target we fail to recognise as editor-only keeps
/// today's behaviour, while a wrongly guarded import would silently break a later unconditional usage.
/// </summary>
[SolutionComponent(Instantiation.DemandAnyThreadSafe)]
public class UnityConditionalImportAvailabilityProvider : IConditionalImportAvailabilityProvider
{
    public bool? IsImportTargetAvailableWithoutSymbols(
        string importedQualifiedName,
        ITreeNode usageContext,
        IReadOnlyList<string> requiredPreprocessorSymbols)
    {
        var sourceFile = usageContext.GetSourceFile();
        var project = sourceFile.ToProjectFile()?.GetProject();
        if (project == null || !UnityEditorOnlyImportUtil.IsUnityProject(project))
            return null;

        var requiredSymbols = UnityEditorOnlyImportUtil.GetSymbolsRequiredByImport(importedQualifiedName, usageContext);

        // nothing Unity can tell us says the target is missing anywhere, so leave the import alone. Abstaining instead
        // would let the caller fall back to scoping on no evidence at all, and since the setting is on by default in
        // Unity that fallback reaches everybody: an import narrowed to '#if DEBUG' still resolves in the editor while
        // failing the release build, which is the very kind of bug this feature exists to prevent
        if (requiredSymbols.Count == 0)
            return true;

        // the symbols are required together, so a region providing only some of them would not be guard enough - and
        // one which provides none of them, '#if UNITY_ANDROID' say, is no guard at all. This is also what keeps a
        // define whose meaning we do not know from being read as an editor guard: only UNITY_EDITOR and the five
        // symbols which imply it satisfy a requirement for UNITY_EDITOR
        return !UnityEditorOnlyImportUtil.AreAllSatisfiedBy(requiredSymbols, requiredPreprocessorSymbols);
    }
}
