#nullable enable
using JetBrains.Application.Parts;
using JetBrains.ProjectModel;
using JetBrains.ReSharper.Daemon.UsageChecking;
using JetBrains.ReSharper.Psi;
using JetBrains.ReSharper.Psi.Modules;
using JetBrains.Util;

namespace JetBrains.ReSharper.Plugins.Unity.CSharp.Feature.Services.SerializeReference
{
    internal record TypeElementIdWrapper(string? FullyQualifiedName, IPsiModule? Module, bool IsCompiledType,
        TypeElementIdWrapper? OwnerType)
    {
    }

    [SolutionComponent(Instantiation.DemandAnyThreadSafe)]
    public class UnityElementIdProvider : IUnityElementIdProvider
    {
        ElementId? IUnityElementIdProvider.GetElementId(IDeclaredElement? element, ITypeElement? ownerType, int index)
            => GetElementIdInternal(element, ownerType, index);

        ElementId IUnityElementIdProvider.GetCompiledTypeElementId(string fullyQualifiedName, IPsiModule module)
            => GetCompiledTypeElementIdInternal(fullyQualifiedName, module);

        ElementId IUnityElementIdProvider.GetCompiledTypeParameterElementId(string ownerFullyQualifiedName, string name,
            uint index, IPsiModule module)
            => GetCompiledTypeParameterElementIdInternal(ownerFullyQualifiedName, name, index, module);

        protected virtual ElementId? GetElementIdInternal(IDeclaredElement? element, ITypeElement? ownerType, int index)
        {
            if (element == null)
                return null;
            if (element is ITypeParameter typeParameter)
            {
                var owner = ownerType ?? typeParameter.OwnerType;
                var parameterIndex = index < 0 ? typeParameter.Index : index;

                var psiModule = owner?.Module;
                var ownerWrapper = new TypeElementIdWrapper(owner?.GetClrName().FullName, psiModule,
                    owner is ICompiledElement, null);

                var typeElementIdWrapper = new TypeElementIdWrapper(
                    typeParameter.ShortName + ":" + parameterIndex,
                    psiModule,
                    typeParameter is ICompiledElement,
                    ownerWrapper);

                return GetElementId(typeElementIdWrapper);
            }

            if (element is ITypeElement typeElement)
            {
                var elementIdWrapper = new TypeElementIdWrapper(typeElement?.GetClrName().FullName,
                    typeElement?.Module, typeElement is ICompiledElement, null);

                return GetElementId(elementIdWrapper);
            }

            return null;
        }

        // The IDs that the metadata entities gave: the full name of the type info, the name and the number of the type parameter
        protected virtual ElementId GetCompiledTypeElementIdInternal(string fullyQualifiedName, IPsiModule module)
        {
            return GetElementId(new TypeElementIdWrapper(fullyQualifiedName, module, true, null));
        }

        protected virtual ElementId GetCompiledTypeParameterElementIdInternal(string ownerFullyQualifiedName, string name,
            uint index, IPsiModule module)
        {
            var ownerWrapper = new TypeElementIdWrapper(ownerFullyQualifiedName, module, true, null);
            return GetElementId(new TypeElementIdWrapper(name + ":" + index, module, true, ownerWrapper));
        }

        private ElementId GetElementId(TypeElementIdWrapper typeElementIdWrapper)
        {
            var hash = new Hash();
            var psiModule = typeElementIdWrapper.Module;
            if (psiModule != null)
                CalculatePsiModuleHash(ref hash, psiModule, typeElementIdWrapper.IsCompiledType);

            PutFullyQualifiedName(ref hash, typeElementIdWrapper.FullyQualifiedName, typeElementIdWrapper.OwnerType);
            hash.Finish();

            var id = new ElementId(hash.Value, typeElementIdWrapper.IsCompiledType);
            return id;
        }

        protected virtual void CalculatePsiModuleHash(ref Hash hash, IPsiModule psiModule, bool isCompiledType)
        {
            CLRUsageCheckingServices.PutPsiModule(ref hash, null, psiModule);
        }

        private void PutFullyQualifiedName(ref Hash hash, string? fullyQualifiedName, TypeElementIdWrapper? owner)
        {
            hash.PutString(fullyQualifiedName);

            if (owner == null)
                return;

            hash.PutInt(GetElementId(owner).Value);
        }
    }
}