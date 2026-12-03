using System;
using System.Linq;
using System.Reflection;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace ModpackHarmonizer
{
    /// <summary>Reads a method from its DLL file, and looks for each piece of game code it uses in the game that's running. Harmony
    /// can't do this: it doesn't report methods that are gone. It compares with the running game, not the game's file, because
    /// some mods add to the game as it loads. This file doesn't use the game, so tools/health_test can test it.</summary>
    internal static class MissingCode
    {
        const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        /// <summary>The first piece of game code that's gone, or null. The token is the method's MetadataToken.</summary>
        internal static string In(string dll, int token, Assembly game)
        {
            using (var module = ModuleDefinition.ReadModule(dll))
                return module.LookupToken(token) is MethodDefinition method ? In(method, game) : null;
        }

        internal static string In(MethodDefinition method, Assembly game)
        {
            if (!method.HasBody) return null;
            string name = game.GetName().Name;
            return method.Body.Instructions.Select(i => Missing(i.Operand, name, game)).FirstOrDefault(m => m != null);
        }

        static string Missing(object used, string name, Assembly game)
        {
            switch (used)
            {
                // the code inside generic ones can't be matched by name, so only their types are checked
                case GenericInstanceMethod g: return MissingType(g.DeclaringType, name, game);
                case MethodReference m when IsGame(m.DeclaringType, name):
                    var type = Find(m.DeclaringType, game);
                    if (type == null) return m.DeclaringType.FullName;
                    return Types(type).Any(t => t.GetMethods(All).Cast<MethodBase>().Concat(t.GetConstructors(All)).Any(x => Same(m, x))) ? null : m.FullName;
                case FieldReference f when IsGame(f.DeclaringType, name):
                    var owner = Find(f.DeclaringType, game);
                    if (owner == null) return f.DeclaringType.FullName;
                    return Types(owner).Any(t => t.GetField(f.Name, All) is FieldInfo x && Matches(f.FieldType, x.FieldType)) ? null : f.FullName;
                case TypeReference t: return MissingType(t, name, game);
                default: return null;
            }
        }

        static string MissingType(TypeReference type, string name, Assembly game) => IsGame(type, name) && Find(type, game) == null ? type.FullName : null;

        /// <summary>It's one of the game's own types. Arrays, generic types and so on aren't checked.</summary>
        static bool IsGame(TypeReference type, string name) => type != null && !(type is TypeSpecification) && !(type is GenericParameter)
            && (type.Scope is AssemblyNameReference a ? a.Name : null) == name;

        static string NameOf(TypeReference type) => type.FullName.Replace('/', '+');

        static Type Find(TypeReference type, Assembly game) => game.GetType(NameOf(type), false);

        static System.Collections.Generic.IEnumerable<Type> Types(Type type)
        {
            for (; type != null; type = type.BaseType) yield return type;
        }

        static bool Same(MethodReference wanted, MethodBase found)
        {
            if (found.Name != wanted.Name || (found is MethodInfo m && !Matches(wanted.ReturnType, m.ReturnType))) return false;
            var parameters = found.GetParameters();
            return parameters.Length == wanted.Parameters.Count && !parameters.Where((p, i) => !Matches(wanted.Parameters[i].ParameterType, p.ParameterType)).Any();
        }

        /// <summary>Compares two types by name. Generic ones are written differently by each side, so only their main names are compared.</summary>
        static bool Matches(TypeReference wanted, Type found)
        {
            if (wanted is RequiredModifierType r) return Matches(r.ElementType, found);
            if (wanted is OptionalModifierType o) return Matches(o.ElementType, found);
            if (wanted is ByReferenceType b) return found.IsByRef && Matches(b.ElementType, found.GetElementType());
            if (wanted is PointerType p) return found.IsPointer && Matches(p.ElementType, found.GetElementType());
            if (wanted is ArrayType a) return found.IsArray && Matches(a.ElementType, found.GetElementType());
            if (wanted is GenericParameter) return true;
            if (wanted is GenericInstanceType g) return found.IsGenericType && NameOf(g.ElementType) == found.GetGenericTypeDefinition().FullName;
            return NameOf(wanted) == found.FullName;
        }
    }
}
