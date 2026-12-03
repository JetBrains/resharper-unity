#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using JetBrains.ProjectModel;
using JetBrains.ReSharper.Plugins.Unity.AsmDef.Feature.Services.Daemon;
using JetBrains.ReSharper.Plugins.Unity.AsmDef.Psi.Caches;
using JetBrains.ReSharper.Plugins.Unity.Core.ProjectModel;
using JetBrains.ReSharper.Plugins.Unity.UnityEditorIntegration;
using JetBrains.ReSharper.Psi;
using JetBrains.ReSharper.Psi.CSharp.Tree;
using JetBrains.ReSharper.Psi.Tree;
using JetBrains.Util;
using JetBrains.Util.DataStructures;

namespace JetBrains.ReSharper.Plugins.Unity.CSharp.Psi.Util;

/// <summary>
/// Decides which conditional compilation symbols an import needs, so that a new 'using' directive can be guarded by
/// them and stay out of the player.
///
/// Where there is no '.Player' project to resolve the target against, availability falls to Unity's own conventions:
/// editor assemblies are named 'UnityEditor*' and editor-only source lives in 'Editor' folders. Both rules are biased
/// towards saying "available anywhere", so a target we fail to recognise is simply not guarded.
/// </summary>
public static class UnityEditorOnlyImportUtil
{
    public const string UnityEditorDefine = "UNITY_EDITOR";
    private const string UnityEditorNamespace = "UnityEditor";

    /// <summary>
    /// How many declarations we check for '#if's before we give up. Each check walks the file from the top, so a file
    /// with many of them gets slow fast. Past the limit, we fall back to the naming conventions.
    /// </summary>
    private const int MaxDeclarationsToInspect = 32;

    /// <summary>
    /// The symbols Unity defines when, and only when, it compiles for the editor. _64 and _ONLY_COMPILATION are
    /// undocumented, but Unity writes them into every generated editor .csproj and into no '.Player' one.
    ///
    /// Closed on purpose: the 'UNITY_EDITOR_' prefix is not reserved, so matching it would read a user define such as
    /// UNITY_EDITOR_TOOLS as an editor guard. An import guarded by it then fails in a player build which defines it.
    /// </summary>
    private static readonly HashSet<string> ourEditorImplyingDefines = new(StringComparer.Ordinal)
    {
        UnityEditorDefine,
        UnityEditorDefine + "_WIN",
        UnityEditorDefine + "_OSX",
        UnityEditorDefine + "_LINUX",
        UnityEditorDefine + "_64",
        UnityEditorDefine + "_ONLY_COMPILATION"
    };

    /// <summary>
    /// Whether compiling with this symbol defined means compiling in the editor, so that a branch which needs it is
    /// just as editor-only as one which needs UNITY_EDITOR itself.
    /// </summary>
    private static bool ImpliesEditor(string symbol)
    {
        return ourEditorImplyingDefines.Contains(symbol);
    }

    /// <summary>
    /// Whether every required symbol is guaranteed by something in <paramref name="availableSymbols"/>, by implication
    /// rather than equality: a region offering UNITY_EDITOR_OSX satisfies a requirement for UNITY_EDITOR.
    /// </summary>
    public static bool AreAllSatisfiedBy(IReadOnlyCollection<string> requiredSymbols, IReadOnlyList<string> availableSymbols)
    {
        foreach (var required in requiredSymbols)
        {
            var satisfied = false;
            foreach (var available in availableSymbols)
            {
                if (Implies(available, required))
                {
                    satisfied = true;
                    break;
                }
            }

            if (!satisfied)
                return false;
        }

        return true;
    }

    /// <summary>
    /// Whether compiling with <paramref name="definedSymbol"/> guarantees <paramref name="requiredSymbol"/> as well.
    /// </summary>
    private static bool Implies(string definedSymbol, string requiredSymbol)
    {
        return definedSymbol.Equals(requiredSymbol, StringComparison.Ordinal)
               || (requiredSymbol.Equals(UnityEditorDefine, StringComparison.Ordinal) && ImpliesEditor(definedSymbol));
    }

    // the reference tracker only knows generated Unity projects; the solution tracker also covers a solution which
    // merely references Unity, which is what tests set up
    public static bool IsUnityProject(IProject project)
    {
        return project.IsUnityProject()
               || project.GetSolution().GetComponent<UnitySolutionTracker>().IsUnityProjectOrHasUnityReference;
    }

    /// <summary>
    /// The conditional compilation symbols this import needs, all of them required together, from everything Unity
    /// itself can tell us: the .asmdef of the assembly declaring the target, the declarations' own '#if's, and failing
    /// both, Unity's naming conventions. Empty when nothing says it needs any, which is the answer to act on: guessing
    /// is worse than doing nothing here.
    ///
    /// <see cref="UnityConditionalImportAvailabilityProvider" /> asks this chain. The steps are private, so a caller
    /// cannot use one of them alone and get a different answer.
    ///
    /// The user's recorded answers are not part of this: they outrank all of it, see
    /// <c>UsingUtil.ResolveNewImportRegionCondition</c>.
    /// </summary>
    public static IReadOnlyCollection<string> GetSymbolsRequiredByImport(string importedQualifiedName, ITreeNode context)
    {
        var sourceFile = context.GetSourceFile();

        var declaringFiles = GetDeclaringFiles(importedQualifiedName, context);

        // the .asmdef of the declaring assembly states its own requirements, no convention needed
        var requiredByAsmDef = GetSymbolsRequiredByAsmDef(declaringFiles, context);
        if (requiredByAsmDef.Count > 0)
            return ExceptGuaranteedByFile(requiredByAsmDef, sourceFile);

        // failing that, the declarations themselves may all sit under the same '#if'
        var requiredByDeclarations = GetSymbolsRequiredByDeclarations(declaringFiles);
        if (requiredByDeclarations.Count > 0)
            return ExceptGuaranteedByFile(requiredByDeclarations, sourceFile);

        // the convention below only ever answers UNITY_EDITOR, which such a file already guarantees
        if (IsEditorOnlyFile(sourceFile))
            return EmptyList<string>.Instance;

        return IsEditorOnlyImportTarget(importedQualifiedName, declaringFiles)
            ? new[] { UnityEditorDefine }
            : EmptyList<string>.Instance;
    }

    /// <summary>
    /// The required symbols less the ones the file is compiled with whatever happens: an 'Editor' folder file has
    /// UNITY_EDITOR defined throughout, so guarding for it would write an always-true region. Only UNITY_EDITOR is
    /// dropped - an editor folder says nothing about *which* editor, so UNITY_EDITOR_OSX and its siblings still stand.
    /// </summary>
    private static IReadOnlyCollection<string> ExceptGuaranteedByFile(
        IReadOnlyCollection<string> requiredSymbols, IPsiSourceFile? sourceFile)
    {
        if (requiredSymbols.Count == 0 || !IsEditorOnlyFile(sourceFile))
            return requiredSymbols;

        return requiredSymbols
            .Where(symbol => !symbol.Equals(UnityEditorDefine, StringComparison.Ordinal))
            .ToList();
    }

    /// <summary>
    /// Whether the file is compiled with UNITY_EDITOR defined throughout, in which case nothing in it has to be guarded.
    /// </summary>
    private static bool IsEditorOnlyFile(IPsiSourceFile? sourceFile)
    {
        var projectFile = sourceFile.ToProjectFile();
        if (projectFile == null)
            return false;

        for (IProjectFolder? folder = projectFile.ParentFolder; folder != null; folder = folder.ParentFolder)
        {
            if (folder is IProject)
                break;

            // Unity lower-cases the script path before looking for '/editor/', so 'Assets/editor' is an editor folder
            // as much as 'Assets/Editor' is; UnityProjectScopeProvider agrees
            if (folder.Name.Equals(UnityFileExtensions.EditorFolderName, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    /// <summary>
    /// The conditional compilation symbols the import needs because the assembly declaring it is only compiled when
    /// they are defined, taken from 'defineConstraints' in that assembly's .asmdef.
    ///
    /// Only entries which are a single positive symbol count. '!SYMBOL' says the assembly exists when the symbol is
    /// absent, which no '#if' around the import can express, and 'A || B' leaves the choice open, so neither gives us a
    /// symbol we could guard with. Where the name is declared in several assemblies, only symbols required by all of
    /// them are returned, since the import stays valid as long as one of the assemblies is compiled.
    /// </summary>
    private static IReadOnlyCollection<string> GetSymbolsRequiredByAsmDef(
        IReadOnlyList<(IClrDeclaredElement Element, HybridCollection<IPsiSourceFile> Files)> declaringFiles,
        ITreeNode context)
    {
        var asmDefCache = context.GetSolution().GetComponent<AsmDefCache>();
        var contextProject = context.GetSourceFile().ToProjectFile()?.GetProject();
        var inspectedProjects = new HashSet<IProject>();
        HashSet<string>? requiredByAll = null;

        // a project is all this step needs of a declaration, and the symbol cache knows the file of each one
        foreach (var (_, files) in declaringFiles)
        {
            foreach (var declaringFile in files)
            {
                var project = declaringFile.ToProjectFile()?.GetProject();
                if (project == null)
                    return EmptyList<string>.Instance;

                // the files of one project share its constraints, so each project is read once
                if (!inspectedProjects.Add(project))
                    continue;

                // our own assembly's constraints are met wherever this file compiles at all, otherwise every import
                // inside a constrained assembly would get an always-true guard
                if (Equals(project, contextProject))
                    return EmptyList<string>.Instance;

                var required = GetSymbolsRequiredByProject(asmDefCache, project);

                // an assembly with no constraints is compiled everywhere, so the import is available everywhere
                if (required.Count == 0)
                    return EmptyList<string>.Instance;

                if (requiredByAll == null)
                    requiredByAll = required;
                else
                    requiredByAll.IntersectWith(required);

                if (requiredByAll.Count == 0)
                    return EmptyList<string>.Instance;
            }
        }

        return (IReadOnlyCollection<string>?)requiredByAll ?? EmptyList<string>.Instance;
    }

    private static HashSet<string> GetSymbolsRequiredByProject(AsmDefCache asmDefCache, IProject project)
    {
        var (assemblyName, location) = asmDefCache.TryGetAsmDefLocationForProject(project.Name);
        var constraints = location.IsEmpty
            ? EmptyList<string>.Instance
            : asmDefCache.GetDefineConstraints(assemblyName);

        var symbols = new HashSet<string>(StringComparer.Ordinal);
        foreach (var constraint in constraints)
        {
            var match = DefineSymbolUtilities.MatchDefineConstraintExpression(constraint);
            if (!match.Success)
                continue;

            var captures = match.Groups["symbol"].Captures;
            if (captures.Count != 1)
                continue;

            var symbol = captures[0].Value;
            if (!symbol.StartsWith("!", StringComparison.Ordinal))
                symbols.Add(symbol);
        }

        return symbols;
    }

    private static List<(IClrDeclaredElement Element, HybridCollection<IPsiSourceFile> Files)> GetDeclaringFiles(
        string importedQualifiedName, ITreeNode context)
    {
        var psiModule = context.GetPsiModule();
        var symbolScope = psiModule.GetPsiServices().Symbols
            .GetSymbolScope(psiModule, withReferences: true, caseSensitive: true);

        return symbolScope.GetElementsByQualifiedName(importedQualifiedName)
            .Select(element => (Element: element, Files: element.GetSourceFiles()))
            .ToList();
    }

    private static bool IsEditorOnlyImportTarget(
        string importedQualifiedName,
        IReadOnlyList<(IClrDeclaredElement Element, HybridCollection<IPsiSourceFile> Files)> declaringFiles)
    {
        if (importedQualifiedName.Equals(UnityEditorNamespace, StringComparison.Ordinal)
            || importedQualifiedName.StartsWith(UnityEditorNamespace + ".", StringComparison.Ordinal))
        {
            return true;
        }

        // compiled elements have no declarations, so a library type is never editor-only by this rule - the only
        // libraries we can classify are the 'UnityEditor*' ones handled above
        var hasDeclaringFiles = false;
        foreach (var (_, files) in declaringFiles)
        {
            foreach (var declaringFile in files)
            {
                if (!IsEditorOnlyFile(declaringFile))
                    return false;

                hasDeclaringFiles = true;
            }
        }

        return hasDeclaringFiles;
    }

    /// <summary>
    /// The conditions of every preprocessor branch the node sits inside, innermost last. A null entry is an '#else',
    /// whose condition cannot be named.
    /// </summary>
    private static IEnumerable<IPreprocessorExpression?> GetEnclosingBranchConditions(ITreeNode node)
    {
        var containingFile = node.GetContainingFile();
        if (containingFile == null)
            return EmptyList<IPreprocessorExpression?>.Instance;

        var nodeOffset = node.GetTreeStartOffset();
        var branchConditions = new Stack<IPreprocessorExpression?>();

        foreach (var directive in containingFile.Descendants<IPreprocessorDirective>().ToEnumerable())
        {
            if (directive.GetTreeStartOffset() >= nodeOffset)
                break;

            switch (directive)
            {
                case IIfDirective ifDirective:
                    branchConditions.Push(ifDirective.Condition);
                    break;

                // an '#elif' or '#else' branch is not the '#if' one, whatever the original condition was
                case IElifDirective elifDirective:
                    if (branchConditions.Count > 0) branchConditions.Pop();
                    branchConditions.Push(elifDirective.Condition);
                    break;

                case IElseDirective:
                    if (branchConditions.Count > 0) branchConditions.Pop();
                    branchConditions.Push(null);
                    break;

                case IEndifDirective:
                    if (branchConditions.Count > 0) branchConditions.Pop();
                    break;
            }
        }

        return branchConditions;
    }

    /// <summary>
    /// The symbols the import needs because every declaration of it sits inside a preprocessor branch requiring them.
    /// A namespace written entirely under '#if DEBUG' is not there without DEBUG, which no .asmdef and no naming
    /// convention would have told us, and which the user should not have to configure.
    ///
    /// A single declaration outside any branch, or a single element with no declarations at all, means the name comes
    /// from somewhere unconditional and nothing is required.
    /// </summary>
    private static IReadOnlyCollection<string> GetSymbolsRequiredByDeclarations(
        IReadOnlyList<(IClrDeclaredElement Element, HybridCollection<IPsiSourceFile> Files)> declaringFiles)
    {
        var declaringFileCount = 0;
        foreach (var (_, files) in declaringFiles)
        {
            // a compiled element has no source files, so the name is in a binary and is there unconditionally
            if (files.Count == 0)
                return EmptyList<string>.Instance;

            declaringFileCount += files.Count;

            // assume that a declaring file holds at least one declaration
            if (declaringFileCount > MaxDeclarationsToInspect)
                return EmptyList<string>.Instance;
        }

        HashSet<string>? requiredByAll = null;
        var totalDeclarations = 0;

        foreach (var (element, files) in declaringFiles)
        {
            var hasDeclarations = false;

            // one file at a time, so that the first unconditional declaration stops the scan before the syntax trees
            // of the remaining files are built
            foreach (var declaringFile in files)
            {
                var declarationsInFile = element.GetDeclarationsIn(declaringFile);
                totalDeclarations += declarationsInFile.Count;

                if (totalDeclarations > MaxDeclarationsToInspect)
                    return EmptyList<string>.Instance;

                foreach (var declaration in declarationsInFile)
                {
                    hasDeclarations = true;

                    var required = GetSymbolsRequiredAt(declaration);
                    if (required.Count == 0)
                        return EmptyList<string>.Instance;

                    if (requiredByAll == null)
                        requiredByAll = required;
                    else
                        requiredByAll.IntersectWith(required);

                    if (requiredByAll.Count == 0)
                        return EmptyList<string>.Instance;
                }
            }

            // the files can give no declaration, for example while one of them is reparsed. As with a compiled
            // element, that is no evidence of a guard
            if (!hasDeclarations)
                return EmptyList<string>.Instance;
        }

        return (IReadOnlyCollection<string>?)requiredByAll ?? EmptyList<string>.Instance;
    }

    private static HashSet<string> GetSymbolsRequiredAt(ITreeNode node)
    {
        var required = new HashSet<string>(StringComparer.Ordinal);
        foreach (var condition in GetEnclosingBranchConditions(node))
            CollectRequiredSymbols(condition, required);

        return required;
    }

    /// <summary>
    /// The symbols without which the expression cannot hold: 'A &amp;&amp; B' needs everything either side needs,
    /// 'A || B' only what both sides need, and a negation needs nothing.
    /// </summary>
    private static void CollectRequiredSymbols(IPreprocessorExpression? expression, HashSet<string> required)
    {
        switch (expression)
        {
            case IPreprocessorAndExpression andExpression:
                CollectRequiredSymbols(andExpression.LeftOperand, required);
                CollectRequiredSymbols(andExpression.RightOperand, required);
                break;

            case IPreprocessorOrExpression orExpression:
            {
                var left = new HashSet<string>(StringComparer.Ordinal);
                var right = new HashSet<string>(StringComparer.Ordinal);
                CollectRequiredSymbols(orExpression.LeftOperand, left);
                CollectRequiredSymbols(orExpression.RightOperand, right);
                left.IntersectWith(right);
                required.UnionWith(left);
                break;
            }

            case IPreprocessorParenthesizedExpression parenthesizedExpression:
                CollectRequiredSymbols(parenthesizedExpression.Operand, required);
                break;

            case IPreprocessorConditionalSymbol conditionalSymbol:
                required.Add(conditionalSymbol.Name);
                break;
        }
    }
}
