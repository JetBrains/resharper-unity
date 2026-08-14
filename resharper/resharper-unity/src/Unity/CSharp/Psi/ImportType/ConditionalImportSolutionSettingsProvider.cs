using JetBrains.Application.Parts;
using JetBrains.Application.Settings;
using JetBrains.Application.Settings.Implementation;
using JetBrains.ProjectModel;
using JetBrains.ReSharper.Plugins.Unity.Core.Application.Settings;
using JetBrains.ReSharper.Psi.CSharp.CodeStyle;
using JetBrains.Util;

namespace JetBrains.ReSharper.Plugins.Unity.CSharp.Psi.ImportType
{
    /// <summary>
    /// Turns on scoping a new import to the conditional compilation of its usage, which is off elsewhere. Unity is where
    /// the mistake actually costs something: an editor-only import outside '#if UNITY_EDITOR' compiles in the editor and
    /// only fails in the player build, long after it was made, and Unity is also the one place where we can tell an
    /// editor-only target from its own conventions rather than from a guess.
    ///
    /// This is a default, not a lock. The mount point sits below the .dotSettings layers, so anybody who dislikes it can
    /// turn it off per solution or per project as usual.
    /// </summary>
    [SolutionComponent(Instantiation.DemandAnyThreadSafe)]
    public class ConditionalImportSolutionSettingsProvider : IUnitySolutionSettingsProvider
    {
        private readonly ISettingsSchema mySettingsSchema;
        private readonly ILogger myLogger;

        public ConditionalImportSolutionSettingsProvider(ISettingsSchema settingsSchema, ILogger logger)
        {
            mySettingsSchema = settingsSchema;
            myLogger = logger;
        }

        public void InitialiseSolutionSettings(ISettingsStorageMountPoint mountPoint)
        {
            var entry = mySettingsSchema.GetScalarEntry((CSharpUsingSettings s) => s.AddImportsUnderUsageConditionalCompilation);
            ScalarSettingsStoreAccess.SetValue(mountPoint, entry, null, true, true, null, myLogger);
        }
    }
}
