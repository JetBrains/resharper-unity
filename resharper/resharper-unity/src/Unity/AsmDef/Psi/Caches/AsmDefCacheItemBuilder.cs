using System.Collections.Generic;

#nullable enable

namespace JetBrains.ReSharper.Plugins.Unity.AsmDef.Psi.Caches
{
    public class AsmDefCacheItemBuilder
    {
        private readonly string myName;
        private readonly int myNameOffset;
        private readonly List<string> myReferences = new();
        private readonly List<AsmDefVersionDefine> myVersionDefines = new();
        private readonly List<string> myDefineConstraints = new();

        public AsmDefCacheItemBuilder(string name, int nameOffset)
        {
            myName = name;
            myNameOffset = nameOffset;
        }

        public void AddReference(string? reference)
        {
            if (reference != null)
                myReferences.Add(reference);
        }

        public void AddDefineConstraint(string? expression)
        {
            if (!string.IsNullOrWhiteSpace(expression))
                myDefineConstraints.Add(expression!);
        }

        public AsmDefCacheItem Build() =>
            new(myName, myNameOffset, myReferences.ToArray(), myVersionDefines.ToArray(), myDefineConstraints.ToArray());

        public void AddVersionDefine(string resourceName, string symbol, string expression)
        {
            var versionDefine = AsmDefVersionDefine.Create(resourceName, symbol, expression);
            if (versionDefine != null)
                myVersionDefines.Add(versionDefine);
        }
    }
}