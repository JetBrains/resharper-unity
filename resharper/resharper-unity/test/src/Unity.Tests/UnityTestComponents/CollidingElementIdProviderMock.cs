#nullable enable
using System;
using JetBrains.Application.Parts;
using JetBrains.ProjectModel;
using JetBrains.ReSharper.Daemon.UsageChecking;
using JetBrains.ReSharper.Psi;
using JetBrains.ReSharper.Psi.Modules;

namespace JetBrains.ReSharper.Plugins.Tests.UnityTestComponents
{
    [SolutionComponent(Instantiation.DemandAnyThreadSafe)]
    public class CollidingElementIdProviderMock : UnityElementIdProviderMock
    {
        private static readonly ElementId ourFixedTypeParamId = new ElementId(42, false);

        [ThreadStatic]
        public static bool ForceCollisions;

        protected override ElementId? GetElementIdInternal(IDeclaredElement? element, ITypeElement? ownerType, int index)
        {
            if (ForceCollisions && element is ITypeParameter)
                return ourFixedTypeParamId;
            return base.GetElementIdInternal(element, ownerType, index);
        }

        protected override ElementId GetCompiledTypeParameterElementIdInternal(string ownerFullyQualifiedName, string name,
            uint index, IPsiModule module)
        {
            if (ForceCollisions)
                return ourFixedTypeParamId;
            return base.GetCompiledTypeParameterElementIdInternal(ownerFullyQualifiedName, name, index, module);
        }
    }
}
