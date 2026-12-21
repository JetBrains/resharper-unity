#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using JetBrains.Collections;
using JetBrains.Diagnostics;
using JetBrains.Metadata.Reader.API;
using JetBrains.Metadata.Utils;
using JetBrains.ReSharper.Daemon.UsageChecking;
using JetBrains.ReSharper.Plugins.Unity.UnityEditorIntegration.Api;
using JetBrains.ReSharper.Psi;
using JetBrains.ReSharper.Psi.Caches;
using JetBrains.ReSharper.Psi.CSharp.Tree;
using JetBrains.ReSharper.Psi.Resolve;
using JetBrains.ReSharper.Psi.Util;
using JetBrains.Util;
using JetBrains.Util.Collections;
using JetBrains.Util.Logging;

namespace JetBrains.ReSharper.Plugins.Unity.CSharp.Feature.Services.SerializeReference
{
    internal record FieldAdapter(bool IsValid,
        bool IsUnityFieldType,
        bool IsObjectTypeField,
        ElementId? CalculateElementId,
        string GetTypeFullName,
        bool IsTypeParameterType, string FieldName)
    {
        public static FieldAdapter InValidFieldAdapter =>
            new(false, false, false, null, String.Empty, false, String.Empty);
    }

    internal record ClassInfoAdapter(ElementId? ElementId,
        CountingSet<ElementId> SuperClasses,
        string FullyQualifiedName,
        Dictionary<ElementId, TypeParameter> TypeParametersDictionary,
        FieldAdapter[] SerializedFields,
        IReadOnlyList<TypeParameterResolve> TypeParameterResolves);

    internal static class SerializeReferenceTypesUtils
    {
        private static readonly ILogger ourLogger = Logger.GetLogger<UnitySerializedReferenceProvider>();

        private static CountingSet<ElementId> CreateCountingSet(IEnumerable<KeyValuePair<ElementId, int>> elementIds)
        {
            var result = new CountingSet<ElementId>();

            foreach (var (key, value) in elementIds)
            {
                if (value <= 0)
                    throw new ArgumentException("Wrong value");

                result.Add(key, value);
            }

            return result;
        }

        private static IDeclaredType? GetUnityTypeOwnerType(ITypeOwner typeOwner)
        {
            Assertion.Require(typeOwner is IProperty or IField);

            var typeOwnerType = typeOwner.Type;

            if (typeOwnerType is IArrayType { Rank: 1 } arrayType) //array
                return arrayType.ElementType as IDeclaredType;

            if (typeOwnerType is not IDeclaredType declaredType)
                return null;


            var typeElement = declaredType.GetTypeElement();

            if (typeElement == null)
                return null;

            var typeParameters = typeElement.TypeParameters;

            if (typeParameters.Count == 0)
                return declaredType;

            var substitution = declaredType.GetSubstitution();

            if (declaredType.IsGenericList()) //List<>
                return substitution[typeParameters[0]] as IDeclaredType;

            return null;
        }

        private static Dictionary<ElementId, TypeParameter> GetTypeParametersDict(
            ITypeElement classLikeDeclaration,
            IUnityElementIdProvider unityElementIdProvider)
        {
            var result = new Dictionary<ElementId, TypeParameter>();

            foreach (var typeParameterOfTypeDeclaration in classLikeDeclaration.GetAllTypeParameters())
            {
                if (typeParameterOfTypeDeclaration == null)
                    continue;

                var elementId =
                    unityElementIdProvider.GetElementId(typeParameterOfTypeDeclaration, classLikeDeclaration);
                if (elementId == null)
                    continue;

                var declaredElementShortName = GetDeclaredElementNameDescription(classLikeDeclaration, typeParameterOfTypeDeclaration);

                var typeParameter = new TypeParameter(elementId.Value, declaredElementShortName,
                    typeParameterOfTypeDeclaration.Index, new CountingSet<ElementId>());

                if (!result.TryAdd(elementId.Value, typeParameter))
                {
                    ourLogger.Warn("Duplicate ElementId {0} for type parameter '{1}' in {2}",
                        elementId.Value, typeParameterOfTypeDeclaration.ShortName, classLikeDeclaration.GetClrName().FullName);
                }
            }

            return result;
        }

        internal static void CollectClassData(ClassInfoAdapter classInfoAdapter,
            ClassMetaInfoDictionary resultInfoTypeToInterfaces,
            CountingSet<TypeParameterResolve> resultTypeParameterResolves)
        {
            var classId = ProcessClassInfo(classInfoAdapter, resultInfoTypeToInterfaces);
            if (classId == null)
                return;

            var typeParameterResolves = classInfoAdapter.TypeParameterResolves;
            for (var index = 0; index < typeParameterResolves.Count; index++)
                resultTypeParameterResolves.Add(typeParameterResolves[index]);

            ProcessFields(classInfoAdapter, resultInfoTypeToInterfaces);
        }

        private static ElementId? ProcessClassInfo(ClassInfoAdapter classAdapter,
            ClassMetaInfoDictionary classMetaInfoDictionary)
        {
            var elementId = classAdapter.ElementId;
            if (elementId == null)
                return elementId;

            var classId = elementId.Value;

            var typeParameters = classAdapter.TypeParametersDictionary;


            var classMetaInfo = new ClassMetaInfo(
                classAdapter.FullyQualifiedName,
                classAdapter.SuperClasses,
                new CountingSet<ElementId>(),
                typeParameters
            );

            if (classMetaInfoDictionary.TryGetValue(classId, out var existedValue))
            {
                ourLogger.Verbose(
                    $"ClassId {classId} already exists. Existed class:{existedValue}, new info: {classMetaInfo}");
                existedValue.UnionWith(classMetaInfo);
            }
            else
            {
                ourLogger.Trace(
                    $"Adding id:{classId}, name:{classMetaInfo.ClassName}, {classAdapter.FullyQualifiedName}");
                classMetaInfoDictionary.Add(classId, classMetaInfo);
            }

            return classId;
        }

        private static void ProcessFields(ClassInfoAdapter classInfoAdapter,
            ClassMetaInfoDictionary resultInfoTypeToInterfaces)
        {
            foreach (var fieldAdapter in classInfoAdapter.SerializedFields)
                CollectFieldData(fieldAdapter,
                    classInfoAdapter.ElementId!.Value,
                    resultInfoTypeToInterfaces);
        }

        private static void CollectFieldData(FieldAdapter field, ElementId classId
            , ClassMetaInfoDictionary resultInfoTypeToInterfaces)
        {
            if (!field.IsValid) return;

            if (!field.IsUnityFieldType) return;

            //object fields won't be serialized in Unity
            if (field.IsObjectTypeField) return;

            var fieldTypeId = field.CalculateElementId;
            if (fieldTypeId == null)
                return;

            if (field.IsTypeParameterType)
            {
                if (resultInfoTypeToInterfaces.TryGetValue(classId, out var containingTypeMetaInfo))
                {
                    if (containingTypeMetaInfo.TypeParameters.TryGetValue(fieldTypeId.Value, out var typeParameter))
                        typeParameter.SerializeReferenceHolders.Add(classId);
                    else //- class is already processed with all type parameters
                        Assertion.Fail(
                            $"TypeParameter should already exists, {nameof(field.FieldName)}:{field.FieldName}");
                }
                else
                {
                    Assertion.Fail($"ClassId '{classId.Value}' should already exists in index");
                }
            }
            else if (resultInfoTypeToInterfaces.TryGetValue(fieldTypeId.Value, out var originalClassMetaInfo))
            {
                originalClassMetaInfo.SerializeReferenceHolders.Add(classId);
            }
            else
            {
                var fieldClassMetaInfo = new ClassMetaInfo(field.GetTypeFullName);
                fieldClassMetaInfo.SerializeReferenceHolders.Add(classId);
                resultInfoTypeToInterfaces.Add(fieldTypeId.Value, fieldClassMetaInfo);
            }
        }

        public static bool HasFieldAttribute(this IProperty property, IClrTypeName clrTypeName)
        {
            Assertion.Require(property != null, "property != null");
            
            var attributes = property.GetDeclarations<IPropertyDeclaration>()
                .SelectMany(declaration => declaration.AttributesEnumerable);
            foreach (var attribute in attributes)
            {
                if (attribute is not { Target: AttributeTarget.Field }) 
                    continue;
                
                var result = attribute.Name.Reference.Resolve();
                    
                if (result.ResolveErrorType != ResolveErrorType.OK || result.DeclaredElement is not ITypeElement typeElement) 
                    continue;
                    
                if (Equals(typeElement.GetClrName(), clrTypeName))
                    return true;
            }

            return false;
        }

        private static FieldAdapter ToAdapter(this ITypeOwner? typeOwner, ITypeElement ownerTypeElement,
            IUnityElementIdProvider provider)
        {
            Assertion.Require(typeOwner is IField or IProperty);

            var isValid = typeOwner is IProperty { IsStatic: false, IsReadonly: false, IsAuto: true, IsWritable: true } property
                          && !property.HasFieldAttribute(PredefinedType.NONSERIALIZED_ATTRIBUTE_CLASS)
                          ||
                          typeOwner is IField { IsStatic: false, IsConstant: false, IsReadonly: false } field
                          && !field.HasAttributeInstance(PredefinedType.NONSERIALIZED_ATTRIBUTE_CLASS, false);

            if (!isValid)
                return FieldAdapter.InValidFieldAdapter;

            var declaredType = GetUnityTypeOwnerType(typeOwner);
            var isUnityFieldType = declaredType != null;
            var isObjectTypeField =
                declaredType != null && Equals(declaredType.GetClrName(), PredefinedType.OBJECT_FQN);
            var elementId = declaredType != null
                ? provider.GetElementId(declaredType.GetTypeElement(), ownerTypeElement)
                : null;
            var typeFullName = GetTypeFullNameDescription(declaredType);
            var fieldName = GetFieldNameDescription(typeOwner);
            var isTypeParameterType = declaredType?.IsOpenType ?? false;

            return new FieldAdapter(isValid, isUnityFieldType, isObjectTypeField, elementId, typeFullName,
                isTypeParameterType, fieldName);
        }

        internal static ClassInfoAdapter ToAdapter(this ITypeElement typeElement,
            IUnityElementIdProvider provider)
        {
            Assertion.Require(typeElement != null, "typeElement != null");
            Assertion.Require(provider != null, "provider != null");

            var elementId = provider.GetElementId(typeElement);
            var superTypes = typeElement.GetSuperTypes().Where(t => !t.IsObject() && !t.IsSystemValueType()).ToList();

            var superClassesEnumerable = superTypes
                .Select(i => i.GetTypeElement())
                .Where(i => i != null
                            && !i.IsObjectClass()
                            && i.Type() is not IArrayType { Rank: 1 }
                            && !i.Type().IsGenericList())
                .Select(i => provider.GetElementId(i))
                .Where(id => id != null)
                .Select(id => new KeyValuePair<ElementId, int>(id!.Value, 1));

            var fullyQualifiedName = GetFullyQualifiedNameDescription(typeElement);

            var typeParametersDictionary = GetTypeParametersDict(typeElement, provider);

            var serializedRefFields = typeElement.Fields
                .Where(field => field != null && field.HasAttributeInstance(KnownTypes.SerializeReference, false))
                .Select(f => f.ToAdapter(typeElement, provider));

            var serializedRefProperties = typeElement.Properties
                .Where(property => property != null)
                .Where(property => property.HasFieldAttribute(KnownTypes.SerializeReference))
                .Select(f => f.ToAdapter(typeElement, provider));

            var typeResolves = GetTypeParameterResolves(provider, superTypes);


            return new ClassInfoAdapter(elementId, CreateCountingSet(superClassesEnumerable), fullyQualifiedName,
                typeParametersDictionary, serializedRefFields.Concat(serializedRefProperties).ToArray(), typeResolves);
        }

        private static List<TypeParameterResolve> GetTypeParameterResolves(IUnityElementIdProvider provider,
            List<IDeclaredType> superTypes)
        {
            var typeResolves = new List<TypeParameterResolve>();

            foreach (var superClass in superTypes)
            {
                var resolveResult = superClass.Resolve();

                var superClassTypeElement = superClass.GetTypeElement();
                if (superClassTypeElement == null)
                    continue;

                var resolveResultSubstitution = resolveResult.Substitution;
                var typeParameters = resolveResultSubstitution.Domain;

                for (var index = 0; index < typeParameters.Count; index++)
                {
                    var typeParameter = typeParameters[index];
                    var type = resolveResultSubstitution[typeParameter];

                    var typeParamElementId = provider.GetElementId(typeParameter, superClassTypeElement, index);

                    if (typeParamElementId == null)
                        continue;

                    var declaredElement = type.GetTypeElement();
                    if (declaredElement == null)
                        continue;

                    var resolvedTypeElementId = provider.GetElementId(declaredElement);
                    if (resolvedTypeElementId == null)
                        continue;

                    typeResolves.Add(new TypeParameterResolve(
                        GetResolutionDescription(typeParameter, declaredElement),
                        typeParamElementId.Value, resolvedTypeElementId.Value
                    ));
                }
            }

            return typeResolves;
        }

        #region Additiona debug info

        internal static bool IsDetailedInfoEnabled()
        {
            return ourLogger.IsEnabled(LoggingLevel.TRACE);
        }

        private static string GetResolutionDescription(ITypeParameter typeParameter, ITypeElement declaredElement)
        {
            if (IsDetailedInfoEnabled())
                return $"{typeParameter.OwnerType?.ShortName}:[{typeParameter.Index}]{typeParameter.ShortName}->{declaredElement.ShortName}";
            return string.Empty;
        }

        private static string GetFullyQualifiedNameDescription(ITypeElement typeElement)
        {
            if (IsDetailedInfoEnabled())
                return typeElement.GetClrName().FullName;
            return string.Empty;
        }

        private static string GetDeclaredElementNameDescription(ITypeElement classLikeDeclaration,
            ITypeParameter typeParameterOfTypeDeclaration)
        {
            if (IsDetailedInfoEnabled())
                return $"{classLikeDeclaration.GetClrName()}<{typeParameterOfTypeDeclaration.ShortName}[{typeParameterOfTypeDeclaration.Index}]>";
            return string.Empty;
        }

        private static string GetFieldNameDescription(ITypeOwner? typeOwner)
        {
            if (IsDetailedInfoEnabled())
                return typeOwner?.ShortName ?? string.Empty;
            return string.Empty;
        }

        private static string GetTypeFullNameDescription(IDeclaredType? declaredType)
        {
            if (IsDetailedInfoEnabled())
                return declaredType != null ? declaredType.GetClrName().FullName : string.Empty;
            return string.Empty;
        }

        #endregion
    }
}
