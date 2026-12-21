#nullable enable
using System;
using System.Collections.Generic;
using JetBrains.Metadata.Access;
using JetBrains.Metadata.Access.ILReader;
using JetBrains.Metadata.Reader.API;
using JetBrains.Metadata.Reader.Impl;
using JetBrains.Metadata.Utils;
using JetBrains.ReSharper.Daemon.UsageChecking;
using JetBrains.ReSharper.Plugins.Unity.UnityEditorIntegration.Api;
using JetBrains.ReSharper.Psi.Modules;
using JetBrains.Util;
using JetBrains.Util.Collections;
using JetBrains.Util.DataStructures.Collections;
using JetBrains.Util.Logging;

namespace JetBrains.ReSharper.Plugins.Unity.CSharp.Feature.Services.SerializeReference
{
    /// <summary>
    /// Makes the <see cref="ClassInfoAdapter"/> of each type definition of a compiled assembly from the metadata rows.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The adapters have the element IDs that the metadata entities gave before: the full name of each type info, and the name and the number of each type parameter.
    /// A TypeRef has the full name of the type definition that it resolves to. Thus, the reader resolves each TypeRef that it uses, as the metadata entities did.
    /// It reads the rows of the type definition (<see cref="IMetadataAssemblyInternals.TryResolveTypeReference"/>), and makes no type info.
    /// A TypeRef that does not resolve gets the type info of <see cref="IMetadataAssembly.GetTypeInfoFromToken"/>, as before.
    /// </para>
    /// <para>
    /// The reader finds the fields with <c>[SerializeReference]</c> in one read of the custom attribute table. It reads no other field.
    /// </para>
    /// <para>
    /// The trace log describes a generic type with the full name of its metadata type. This name has the assembly names of the type arguments.
    /// Only for these descriptions, and only when the trace log is on, the reader makes the metadata entities.
    /// </para>
    /// <para>
    /// Metadata that is not valid can have a type that the metadata entities did not describe. There, they threw an exception or gave an undecoded type.
    /// The reader skips such a type. Examples are a type argument without a type parameter, and a field type that is an array of arrays.
    /// </para>
    /// </remarks>
    internal sealed class CompiledClassInfoReader
    {
        // The limit of the nested types in a signature, as in the decoder of the compiled PSI (ReflectionTypeBuilder)
        private const int MaxSignatureDepth = 128;

        private const int BaseTypeIndex = -1;

        private static readonly ILogger ourLogger = Logger.GetLogger<UnitySerializedReferenceProvider>();
        private static readonly Utf8TypeName ourSerializeReferenceName = Utf8TypeName.FromClrTypeName(KnownTypes.SerializeReference);
        private static readonly Utf8TypeName ourSystemArrayName = Utf8TypeName.FromClrTypeName(new ClrTypeName(StandardTypeNames.Array));

        private readonly IMetadataAssembly myAssembly;
        private readonly IMetadataAccess myAccess;
        private readonly IPsiModule myModule;
        private readonly IUnityElementIdProvider myProvider;
        private readonly bool myIsDetailedInfoEnabled;

        // The fields with [SerializeReference], sorted by the RID
        private readonly MetadataToken[] mySerializeReferenceFields;

        // The class types of the TypeDef and TypeRef tokens in the signatures
        private readonly Dictionary<MetadataToken, ClassTypeInfo> myClassTypes = new();

        public CompiledClassInfoReader(IMetadataAssembly assembly, IPsiModule module, IUnityElementIdProvider provider)
        {
            myAssembly = assembly;
            myAccess = assembly.MetadataAccess;
            myModule = module;
            myProvider = provider;
            myIsDetailedInfoEnabled = SerializeReferenceTypesUtils.IsDetailedInfoEnabled();
            mySerializeReferenceFields = CollectSerializeReferenceFields(myAccess);
        }

        public ClassInfoAdapter CreateAdapter(in MetadataTypeDefinition type)
        {
            var fullyQualifiedName = type.GetFullyQualifiedName();
            var owner = new ClassTypeInfo(fullyQualifiedName, myAccess, type.Token, null);

            var elementId = myProvider.GetCompiledTypeElementId(fullyQualifiedName, myModule);

            // The interfaces first and then the base type, as the metadata entities gave them
            var superClasses = new CountingSet<ElementId>();
            List<TypeParameterResolve>? typeParameterResolves = null;

            var interfaceIndex = 0;
            foreach (var interfaceImplementation in myAccess.GetInterfaceImplementations(type.Token))
            {
                var interfaceType = myAccess.GetInterfaceImplementationProperties(interfaceImplementation).Interface;
                AddSuperType(owner, interfaceType, interfaceIndex++, superClasses, ref typeParameterResolves);
            }

            if (!type.BaseType.IsNil)
                AddSuperType(owner, type.BaseType, BaseTypeIndex, superClasses, ref typeParameterResolves);

            return new ClassInfoAdapter(elementId, superClasses, myIsDetailedInfoEnabled ? fullyQualifiedName : string.Empty,
                GetTypeParameters(owner), GetSerializedFields(owner),
                (IReadOnlyList<TypeParameterResolve>?)typeParameterResolves ?? EmptyArray<TypeParameterResolve>.Instance);
        }

        private static MetadataToken[] CollectSerializeReferenceFields(IMetadataAccess access)
        {
            using var fields = PooledList<MetadataToken>.GetInstance();

            if (access is ILReaderMetadataAccess ilReaderMetadataAccess)
            {
                using var customAttributes = PooledList<MetadataToken>.GetInstance();
                ilReaderMetadataAccess.CollectCustomAttributes(ourSerializeReferenceName, customAttributes);

                foreach (var customAttribute in customAttributes)
                {
                    var owner = access.GetCustomAttributeProperties(customAttribute).Parent;
                    if (owner.IsField)
                        fields.Add(owner);
                }
            }
            else
            {
                // Only Edit and Continue metadata has another access. It does not get to the assembly caches, but the attributes of each field give the same fields.
                foreach (var field in access.GetFields())
                {
                    if (access.HasCustomAttribute(field, ourSerializeReferenceName))
                        fields.Add(field);
                }
            }

            if (fields.Count == 0)
                return EmptyArray<MetadataToken>.Instance;

            // A field with two attributes is in the list two times
            fields.Sort(static (x, y) => x.RID.CompareTo(y.RID));

            var count = 1;
            for (var index = 1; index < fields.Count; index++)
            {
                if (fields[index] != fields[count - 1])
                    fields[count++] = fields[index];
            }

            fields.RemoveRange(count, fields.Count - count);
            return fields.ToArray();
        }

        private void AddSuperType(in ClassTypeInfo owner, MetadataToken token, int superTypeIndex,
            CountingSet<ElementId> superClasses, ref List<TypeParameterResolve>? typeParameterResolves)
        {
            // The metadata entities skipped a base type that is not a class type, and threw an exception for such an interface
            if (!TryReadClassType(token, out var superType))
                return;

            var superTypeName = GetClassTypeName(superType);

            // IMetadataType.FullName of a generic type has the type arguments, so only a type without them is System.Object
            if (superType.Number == 0 && superTypeName == StandardTypeNames.Object)
                return;

            if (superTypeName != StandardTypeNames.ValueType && !IsArrayType(superType) && superTypeName != StandardTypeNames.List1)
                superClasses.Add(myProvider.GetCompiledTypeElementId(superTypeName, myModule), 1);

            var argumentsReader = superType.Next;
            for (var index = 0u; index < superType.Number; index++)
            {
                var argumentReader = argumentsReader;
                var hasNextArgument = TrySkipType(ref argumentsReader, depth: 0);

                if (TryCreateTypeParameterResolve(owner, superType, superTypeName, superTypeIndex, index, argumentReader, out var resolve))
                    (typeParameterResolves ??= new List<TypeParameterResolve>()).Add(resolve);

                if (!hasNextArgument)
                    break;
            }
        }

        private bool TryCreateTypeParameterResolve(in ClassTypeInfo owner, in SignatureType superType, string superTypeName,
            int superTypeIndex, uint index, BlobSliceReader argumentReader, out TypeParameterResolve resolve)
        {
            resolve = null!;

            // The metadata entities threw an exception for a type argument without a type parameter
            if (!TryGetTypeParameter(GetClassTypeInfo(superType.Token), index, out var parameterName, out var parameterNumber))
                return false;

            var parameterId = myProvider.GetCompiledTypeParameterElementId(superTypeName, parameterName, parameterNumber, myModule);

            if (!TryReadType(argumentReader, out var argument))
                return false;

            ElementId resolvedId;
            string? typeParameterName = null;

            switch (argument.Kind)
            {
                case SignatureTypeKind.TypeParameter:
                    // The metadata entities threw an exception for a method type parameter, and for a type parameter that the type does not have
                    if (argument.IsMethodTypeParameter || !TryGetTypeParameter(owner, argument.Number, out var name, out var number))
                        return false;

                    resolvedId = myProvider.GetCompiledTypeParameterElementId(owner.FullyQualifiedName, name, number, myModule);
                    typeParameterName = name;
                    break;

                case SignatureTypeKind.Class:
                    resolvedId = myProvider.GetCompiledTypeElementId(GetClassTypeName(argument), myModule);
                    break;

                default:
                    return false;
            }

            resolve = new TypeParameterResolve(GetResolutionDescription(owner.Definition, superTypeIndex, index, typeParameterName),
                parameterId, resolvedId);
            return true;
        }

        private Dictionary<ElementId, TypeParameter> GetTypeParameters(in ClassTypeInfo owner)
        {
            var result = new Dictionary<ElementId, TypeParameter>();

            foreach (var parameter in myAccess.GetGenericParameters(owner.Definition))
            {
                var properties = myAccess.GetGenericParameterProperties(parameter);
                var name = properties.Name;
                var number = properties.ParamIndex;

                var elementId = myProvider.GetCompiledTypeParameterElementId(owner.FullyQualifiedName, name, number, myModule);
                var description = myIsDetailedInfoEnabled ? $"{owner.FullyQualifiedName}<{name}[{number}]>" : string.Empty;

                var typeParameter = new TypeParameter(elementId, description, (int)number, new CountingSet<ElementId>());
                if (!result.TryAdd(elementId, typeParameter))
                {
                    ourLogger.Warn("Duplicate ElementId {0} for type parameter '{1}' in {2}",
                        elementId.Value, name, owner.FullyQualifiedName);
                }
            }

            return result;
        }

        private FieldAdapter[] GetSerializedFields(in ClassTypeInfo owner)
        {
            var serializeReferenceFields = mySerializeReferenceFields;
            if (serializeReferenceFields.Length == 0)
                return EmptyArray<FieldAdapter>.Instance;

            var fields = myAccess.GetFields(owner.Definition);
            if (fields.Length == 0)
                return EmptyArray<FieldAdapter>.Instance;

            // The first field with the attribute that is not before the fields of the type
            int start = 0, end = serializeReferenceFields.Length;
            while (start < end)
            {
                var middle = start + (end - start) / 2;
                if (serializeReferenceFields[middle].RID < fields.StartRid)
                    start = middle + 1;
                else
                    end = middle;
            }

            if (start == serializeReferenceFields.Length || serializeReferenceFields[start].RID > fields.EndRid)
                return EmptyArray<FieldAdapter>.Instance;

            using var result = PooledList<FieldAdapter>.GetInstance();
            for (var index = start; index < serializeReferenceFields.Length && serializeReferenceFields[index].RID <= fields.EndRid; index++)
                result.Add(CreateFieldAdapter(owner, serializeReferenceFields[index]));

            return result.ToArray();
        }

        private FieldAdapter CreateFieldAdapter(in ClassTypeInfo owner, MetadataToken field)
        {
            var properties = myAccess.GetFieldProperties(field);

            // A property with a backing field has a field too.
            // The metadata entities also gave IsLiteral for a decimal field with [DecimalConstant]. Compilers put this attribute only on a constant, which is static.
            const CorFieldAttr notSerializedFieldFlags = CorFieldAttr.fdStatic | CorFieldAttr.fdLiteral | CorFieldAttr.fdInitOnly | CorFieldAttr.fdNotSerialized;
            if ((properties.FieldFlags & notSerializedFieldFlags) != 0)
                return FieldAdapter.InValidFieldAdapter;

            var fieldName = myIsDetailedInfoEnabled ? properties.Name : string.Empty;

            if (!TryGetUnityFieldType(properties.SignatureBlob, out var fieldType))
                return new FieldAdapter(true, false, false, null, string.Empty, false, fieldName);

            switch (fieldType.Kind)
            {
                case SignatureTypeKind.TypeParameter:
                {
                    // The metadata entities threw an exception for a method type parameter, and for a type parameter that the type does not have
                    if (fieldType.IsMethodTypeParameter || !TryGetTypeParameter(owner, fieldType.Number, out var name, out var number))
                        return new FieldAdapter(true, true, false, null, string.Empty, true, fieldName);

                    // IMetadataType.FullName of a type parameter is its name
                    var elementId = myProvider.GetCompiledTypeParameterElementId(owner.FullyQualifiedName, name, number, myModule);
                    return new FieldAdapter(true, true, name == StandardTypeNames.Object, elementId,
                        myIsDetailedInfoEnabled ? name : string.Empty, true, fieldName);
                }

                case SignatureTypeKind.Class:
                {
                    var className = GetClassTypeName(fieldType);
                    var elementId = myProvider.GetCompiledTypeElementId(className, myModule);

                    var typeFullName = !myIsDetailedInfoEnabled ? string.Empty
                        : fieldType.Number == 0 ? className
                        : GetGenericFieldTypeFullName(owner.Definition, field);

                    return new FieldAdapter(true, true, fieldType.Number == 0 && className == StandardTypeNames.Object, elementId,
                        typeFullName, false, fieldName);
                }

                default:
                    // The metadata entities threw an exception for an array of arrays, and for a pointer in an array or a list
                    return new FieldAdapter(true, true, false, null, string.Empty, false, fieldName);
            }
        }

        // The type of the field that Unity serializes: the field type, the element type of an array, or the type argument of List<T>
        private bool TryGetUnityFieldType(in BlobSlice signature, out SignatureType unityFieldType)
        {
            unityFieldType = default;

            var reader = signature.CreateReader();
            if (!HasRemainingBytes(reader))
                return false;

            // The FIELD prolog. The metadata entities asserted it, and then read the type after it.
            reader.ReadByte();

            if (!TryReadType(reader, out var fieldType))
                return false;

            switch (fieldType.Kind)
            {
                case SignatureTypeKind.TypeParameter:
                    unityFieldType = fieldType;
                    return true;

                case SignatureTypeKind.Array:
                    return fieldType.Number == 1 && TryReadType(fieldType.Next, out unityFieldType);

                case SignatureTypeKind.Class:
                    if (fieldType.Number == 0)
                    {
                        unityFieldType = fieldType;
                        return true;
                    }

                    return GetClassTypeName(fieldType) == StandardTypeNames.List1 && fieldType.Number > 0 && TryReadType(fieldType.Next, out unityFieldType);

                default:
                    return false;
            }
        }

        private bool TryReadClassType(MetadataToken token, out SignatureType classType)
        {
            if (token.IsTypeDef || token.IsTypeRef)
            {
                classType = new SignatureType { Kind = SignatureTypeKind.Class, Token = token };
                return true;
            }

            classType = default;
            if (!token.IsTypeSpec || !myAccess.IsInTable(token))
                return false;

            var blob = myAccess.GetTypeSpecBlob(token);
            return !blob.IsEmpty() && TryReadType(blob.CreateReader(), out classType) && classType.Kind == SignatureTypeKind.Class;
        }

        private string GetClassTypeName(in SignatureType classType)
        {
            if (classType.Token.IsNil)
                return GetWellKnownTypeInfo(classType.WellKnownType).FullyQualifiedName;

            return GetClassTypeInfo(classType.Token).FullyQualifiedName;
        }

        // The base type of the type is System.Array
        private bool IsArrayType(in SignatureType classType)
        {
            if (classType.Token.IsNil)
                return GetWellKnownTypeInfo(classType.WellKnownType).IsArray();

            var classTypeInfo = GetClassTypeInfo(classType.Token);
            if (classTypeInfo.Access is { } access)
            {
                // A type forward keeps the name of the type, so the name of the base type row is the name of the base type info
                return access.IsTopLevelTypeNamed(new MetadataTypeDefinition(access, classTypeInfo.Definition).BaseType, ourSystemArrayName);
            }

            return classTypeInfo.TypeInfo!.IsArray();
        }

        private IMetadataTypeInfo GetWellKnownTypeInfo(ElementType elementType) =>
            myAssembly.Internals.Loader.GetWellKnownType(elementType);

        private ClassTypeInfo GetClassTypeInfo(MetadataToken token)
        {
            if (myClassTypes.TryGetValue(token, out var classTypeInfo))
                return classTypeInfo;

            if (token.IsTypeDef && myAccess.IsInTable(token))
            {
                var name = new MetadataTypeDefinition(myAccess, token).GetFullyQualifiedName();
                classTypeInfo = new ClassTypeInfo(name, myAccess, token, null);
            }
            else if (token.IsTypeRef && myAssembly.Internals.TryResolveTypeReference(token, out var assembly, out var definition))
            {
                var access = assembly.MetadataAccess;
                var name = new MetadataTypeDefinition(access, definition).GetFullyQualifiedName();
                classTypeInfo = new ClassTypeInfo(name, access, definition, null);
            }
            else
            {
                // A TypeRef that does not resolve, or a token outside of its table
                var typeInfo = myAssembly.GetTypeInfoFromToken(token);
                classTypeInfo = new ClassTypeInfo(typeInfo.FullyQualifiedName, null, MetadataToken.Nil, typeInfo);
            }

            myClassTypes.Add(token, classTypeInfo);
            return classTypeInfo;
        }

        // The type parameter at the index in the GenericParam rows of the type, as IMetadataTypeInfo.TypeParameters gives it
        private static bool TryGetTypeParameter(in ClassTypeInfo classType, uint index, out string name, out uint number)
        {
            if (classType.Access is { } access)
            {
                var parameters = access.GetGenericParameters(classType.Definition);
                if (index < (uint)parameters.Length)
                {
                    var properties = access.GetGenericParameterProperties(new MetadataToken(MetadataTableId.GenericParam, parameters.StartRid + (int)index));
                    name = properties.Name;
                    number = properties.ParamIndex;
                    return true;
                }
            }
            else if (classType.TypeInfo is { } typeInfo)
            {
                // The type info of an unresolved type has a type parameter for each arity suffix of its name
                var typeParameters = typeInfo.TypeParameters;
                if (index < (uint)typeParameters.Length)
                {
                    name = typeParameters[index].Name;
                    number = typeParameters[index].Index;
                    return true;
                }
            }

            name = string.Empty;
            number = 0;
            return false;
        }

        // The trace log describes a generic type with IMetadataType.FullName, so the description of a resolve reads the metadata entities
        private string GetResolutionDescription(MetadataToken typeToken, int superTypeIndex, uint index, string? typeParameterName)
        {
            if (!myIsDetailedInfoEnabled)
                return string.Empty;

            var typeInfo = myAssembly.GetTypeInfoFromToken(typeToken);

            IMetadataClassType? superType;
            if (superTypeIndex == BaseTypeIndex)
            {
                superType = typeInfo.Base;
            }
            else
            {
                var interfaces = typeInfo.InterfaceImplementations;
                superType = superTypeIndex < interfaces.Length ? interfaces[superTypeIndex].Interface : null;
            }

            if (superType == null || index >= superType.Arguments.Length)
                return string.Empty;

            var argument = superType.Arguments[index];
            return $"{superType.FullName}:[{index}]{argument.FullName}->{typeParameterName ?? argument.FullName}";
        }

        // The trace log describes a generic type with IMetadataType.FullName, so the description of a generic field type reads the metadata entities
        private string GetGenericFieldTypeFullName(MetadataToken typeToken, MetadataToken field)
        {
            foreach (var metadataField in myAssembly.GetTypeInfoFromToken(typeToken).GetFields())
            {
                if (metadataField.Token != field)
                    continue;

                var unityFieldType = metadataField.Type switch
                {
                    IMetadataArrayType arrayType => arrayType.ElementType,
                    IMetadataClassType { Arguments.Length: > 0 } listType => listType.Arguments[0],
                    var fieldType => fieldType
                };

                return unityFieldType.FullName;
            }

            return string.Empty;
        }

        // Reads the kind of the type and the parts of it that the reader needs. The custom modifiers do not change the kind, as in the metadata entities.
        private static bool TryReadType(BlobSliceReader reader, out SignatureType type)
        {
            type = default;

            while (true)
            {
                if (!HasRemainingBytes(reader))
                    return false;

                var elementType = (ElementType)reader.ReadByte();
                switch (elementType)
                {
                    case ElementType.CmodReqd:
                    case ElementType.CmodOpt:
                        if (!HasRemainingBytes(reader))
                            return false;

                        reader.ReadCompressedInteger();
                        continue;

                    case ElementType.Pinned:
                    case ElementType.Internal:
                    case ElementType.Modifier:
                    case ElementType.Sentinel:
                        continue;

                    case ElementType.Void:
                    case ElementType.Bool:
                    case ElementType.Char:
                    case ElementType.I1:
                    case ElementType.U1:
                    case ElementType.I2:
                    case ElementType.U2:
                    case ElementType.I4:
                    case ElementType.U4:
                    case ElementType.I8:
                    case ElementType.U8:
                    case ElementType.R4:
                    case ElementType.R8:
                    case ElementType.I:
                    case ElementType.U:
                    case ElementType.Object:
                    case ElementType.String:
                    case ElementType.TypedByRef:
                        type.Kind = SignatureTypeKind.Class;
                        type.WellKnownType = elementType;
                        return true;

                    case ElementType.Class:
                    case ElementType.ValueType:
                        return TryReadClassToken(ref reader, ref type);

                    case ElementType.GenericInst:
                    {
                        if (!HasRemainingBytes(reader))
                            return false;

                        var genericType = (ElementType)reader.ReadByte();

                        // The metadata entities threw an exception for a generic type that is not a class type
                        if (genericType != ElementType.Class && genericType != ElementType.ValueType)
                            return true;

                        if (!TryReadClassToken(ref reader, ref type) || type.Kind != SignatureTypeKind.Class || !HasRemainingBytes(reader))
                            return false;

                        type.Number = reader.ReadCompressedInteger();
                        type.Next = reader;
                        return true;
                    }

                    case ElementType.Var:
                    case ElementType.MVar:
                        if (!HasRemainingBytes(reader))
                            return false;

                        type.Kind = SignatureTypeKind.TypeParameter;
                        type.IsMethodTypeParameter = elementType == ElementType.MVar;
                        type.Number = reader.ReadCompressedInteger();
                        return true;

                    case ElementType.SzArray:
                        type.Kind = SignatureTypeKind.Array;
                        type.Number = 1;
                        type.Next = reader;
                        return true;

                    case ElementType.Array:
                        type.Next = reader;
                        if (!TrySkipType(ref reader, depth: 0) || !HasRemainingBytes(reader))
                            return false;

                        type.Kind = SignatureTypeKind.Array;
                        type.Number = reader.ReadCompressedInteger();
                        return true;

                    default:
                        // A pointer, a reference, a function pointer, or an element type that is not valid in a signature
                        return true;
                }
            }
        }

        private static bool TryReadClassToken(ref BlobSliceReader reader, ref SignatureType type)
        {
            if (!HasRemainingBytes(reader))
                return false;

            // The metadata entities decoded a TypeSpec after CLASS without the type parameters of the type. Compilers do not emit it.
            var token = reader.ReadTypeDefOrTypeRefEncoded();
            if (token.IsTypeDef || token.IsTypeRef)
            {
                type.Kind = SignatureTypeKind.Class;
                type.Token = token;
            }

            return true;
        }

        private static bool TrySkipType(ref BlobSliceReader reader, int depth)
        {
            if (depth > MaxSignatureDepth)
                return false;

            while (true)
            {
                if (!HasRemainingBytes(reader))
                    return false;

                switch ((ElementType)reader.ReadByte())
                {
                    case ElementType.CmodReqd:
                    case ElementType.CmodOpt:
                        if (!HasRemainingBytes(reader))
                            return false;

                        reader.ReadCompressedInteger();
                        continue;

                    case ElementType.Pinned:
                    case ElementType.Internal:
                    case ElementType.Modifier:
                    case ElementType.Sentinel:
                    case ElementType.Ptr:
                    case ElementType.ByRef:
                    case ElementType.SzArray:
                        continue;

                    case ElementType.Void:
                    case ElementType.Bool:
                    case ElementType.Char:
                    case ElementType.I1:
                    case ElementType.U1:
                    case ElementType.I2:
                    case ElementType.U2:
                    case ElementType.I4:
                    case ElementType.U4:
                    case ElementType.I8:
                    case ElementType.U8:
                    case ElementType.R4:
                    case ElementType.R8:
                    case ElementType.I:
                    case ElementType.U:
                    case ElementType.Object:
                    case ElementType.String:
                    case ElementType.TypedByRef:
                        return true;

                    case ElementType.Class:
                    case ElementType.ValueType:
                    case ElementType.Var:
                    case ElementType.MVar:
                        if (!HasRemainingBytes(reader))
                            return false;

                        reader.ReadCompressedInteger();
                        return true;

                    case ElementType.GenericInst:
                    {
                        if (!TrySkipType(ref reader, depth + 1) || !HasRemainingBytes(reader))
                            return false;

                        var argumentCount = reader.ReadCompressedInteger();
                        for (var index = 0u; index < argumentCount; index++)
                        {
                            if (!TrySkipType(ref reader, depth + 1))
                                return false;
                        }

                        return true;
                    }

                    case ElementType.Array:
                    {
                        // The element type, the rank, the sizes and the lower bounds
                        if (!TrySkipType(ref reader, depth + 1) || !HasRemainingBytes(reader))
                            return false;

                        reader.ReadCompressedInteger();
                        return TrySkipCompressedIntegers(ref reader) && TrySkipCompressedIntegers(ref reader);
                    }

                    case ElementType.FnPtr:
                    {
                        // The calling convention, the count of the generic parameters, the count of the parameters, the return type and the parameter types
                        if (!HasRemainingBytes(reader))
                            return false;

                        var callingConvention = reader.ReadByte();
                        if ((callingConvention & (byte)Prologs.Generic) != 0)
                        {
                            if (!HasRemainingBytes(reader))
                                return false;

                            reader.ReadCompressedInteger();
                        }

                        if (!HasRemainingBytes(reader))
                            return false;

                        var parameterCount = reader.ReadCompressedInteger();
                        for (var index = 0L; index <= parameterCount; index++)
                        {
                            if (!TrySkipType(ref reader, depth + 1))
                                return false;
                        }

                        return true;
                    }

                    default:
                        return false;
                }
            }
        }

        // A count, and then the compressed integers. A signed integer has the same length as an unsigned one.
        private static bool TrySkipCompressedIntegers(ref BlobSliceReader reader)
        {
            if (!HasRemainingBytes(reader))
                return false;

            var count = reader.ReadCompressedInteger();
            for (var index = 0u; index < count; index++)
            {
                if (!HasRemainingBytes(reader))
                    return false;

                reader.ReadCompressedInteger();
            }

            return true;
        }

        private static bool HasRemainingBytes(in BlobSliceReader reader) => reader.Position < reader.Length;

        private enum SignatureTypeKind : byte
        {
            // A pointer, a reference, a function pointer, or a form that the reader does not need
            Other,
            Class,
            TypeParameter,
            Array
        }

        // The start of a type in a signature
        private struct SignatureType
        {
            public SignatureTypeKind Kind;

            // A class type: the TypeDef or TypeRef token, or a nil token for a well-known type
            public MetadataToken Token;
            public ElementType WellKnownType;

            // A class type: the count of the type arguments. A type parameter: its index. An array: its rank.
            public uint Number;
            public bool IsMethodTypeParameter;

            // A class type: the reader at the first type argument. An array: the reader at the element type.
            public BlobSliceReader Next;
        }

        private readonly struct ClassTypeInfo(string fullyQualifiedName, IMetadataAccess? access, MetadataToken definition, IMetadataTypeInfo? typeInfo)
        {
            public readonly string FullyQualifiedName = fullyQualifiedName;

            // The access and the TypeDef token of the type definition, or null and a nil token for a type info
            public readonly IMetadataAccess? Access = access;
            public readonly MetadataToken Definition = definition;

            // The type info of a TypeRef that does not resolve
            public readonly IMetadataTypeInfo? TypeInfo = typeInfo;
        }
    }
}
