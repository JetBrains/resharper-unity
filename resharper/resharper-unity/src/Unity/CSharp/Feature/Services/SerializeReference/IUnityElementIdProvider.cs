#nullable enable
using JetBrains.Application.Parts;
using JetBrains.ReSharper.Daemon.UsageChecking;
using JetBrains.ReSharper.Psi;
using JetBrains.ReSharper.Psi.Modules;

namespace JetBrains.ReSharper.Plugins.Unity.CSharp.Feature.Services.SerializeReference
{
    [DerivedComponentsInstantiationRequirement(InstantiationRequirement.DeadlockSafe)]
    public interface IUnityElementIdProvider
    {
        ElementId? GetElementId(IDeclaredElement? element, ITypeElement? ownerType = null, int index = -1);

        /// <summary>
        /// Gets the ID of a type of a compiled assembly from the metadata.
        /// </summary>
        /// <param name="fullyQualifiedName">The full name of the type definition, for example <c>Namespace.Outer`1+Inner</c>.</param>
        /// <param name="module">The module of the assembly that the metadata comes from.</param>
        ElementId GetCompiledTypeElementId(string fullyQualifiedName, IPsiModule module);

        /// <summary>
        /// Gets the ID of a type parameter of a type of a compiled assembly from the metadata.
        /// </summary>
        /// <param name="ownerFullyQualifiedName">The full name of the type definition that declares the type parameter.</param>
        /// <param name="name">The name of the type parameter.</param>
        /// <param name="index">The number of the type parameter in its GenericParam row.</param>
        /// <param name="module">The module of the assembly that the metadata comes from.</param>
        ElementId GetCompiledTypeParameterElementId(string ownerFullyQualifiedName, string name, uint index, IPsiModule module);
    }
}