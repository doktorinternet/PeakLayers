using System;
using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace PeakLayers
{
    /// <summary>
    /// Compares everything our own DLL uses from the game, Unity and Photon with the installed files, without running any
    /// of it. The DLL itself lists what it uses, so there is nothing to keep up to date here.
    /// </summary>
    public static class GameReferences
    {
        // Not part of the game. If one of these did not fit, we would not be running.
        private static readonly string[] NotTheGame = { "netstandard", "mscorlib", "System", "BepInEx", "0Harmony", "Mono.Cecil" };

        /// <summary>What is missing, changed or no longer accessible. Empty if all is well.</summary>
        /// <param name="modPath">Our own DLL.</param>
        /// <param name="folders">Where to look for the game's DLLs, in this order.</param>
        public static List<string> FindProblems(string modPath, params string[] folders)
        {
            var problems = new List<string>();
            using (var resolver = new DefaultAssemblyResolver())
            {
                foreach (string preset in resolver.GetSearchDirectories()) resolver.RemoveSearchDirectory(preset);
                foreach (string folder in folders) resolver.AddSearchDirectory(folder);
                using (ModuleDefinition mod = ModuleDefinition.ReadModule(modPath, new ReaderParameters { AssemblyResolver = resolver }))
                {
                    foreach (TypeReference type in mod.GetTypeReferences()) Check(problems, type, type.FullName, () => IsAccessible(type.Resolve()));
                    foreach (MemberReference member in mod.GetMemberReferences())
                    {
                        if (member.DeclaringType is ArrayType) continue; // Made by the runtime.
                        Check(problems, member.DeclaringType, Name(member), () => IsAccessible(member));
                    }
                    foreach (TypeDefinition type in mod.GetTypes()) CheckNames(problems, type);
                    CheckItemTypes(problems, mod, resolver);
                }
            }
            return problems.Distinct().ToList();
        }

        private static void Check(List<string> problems, TypeReference owner, string what, Func<bool> exists)
        {
            string assembly = owner.GetElementType().Scope?.Name ?? "";
            if (NotTheGame.Any(name => assembly == name || assembly.StartsWith(name + "."))) return;
            try
            {
                if (!exists()) problems.Add(what);
            }
            catch (AssemblyResolutionException e)
            {
                problems.Add(e.AssemblyReference.Name + ".dll");
            }
        }

        private static string Name(MemberReference member) { return member.DeclaringType.GetElementType().Name + "." + member.Name; }

        private static bool IsAccessible(TypeDefinition type)
        {
            return type != null && (type.IsPublic || (type.IsNestedPublic && IsAccessible(type.DeclaringType)));
        }

        // Resolving compares names, parameters and types.
        private static bool IsAccessible(MemberReference member)
        {
            switch (member)
            {
                case MethodReference reference:
                    MethodDefinition method = reference.Resolve();
                    return method != null && (method.IsPublic || method.IsFamily || method.IsFamilyOrAssembly);
                case FieldReference reference:
                    FieldDefinition field = reference.Resolve();
                    return field != null && (field.IsPublic || field.IsFamily || field.IsFamilyOrAssembly);
                default:
                    return true;
            }
        }

        /// <summary>What we reach by its name in a text: the methods we patch, and private fields.</summary>
        private static void CheckNames(List<string> problems, TypeDefinition type)
        {
            foreach (CustomAttribute patch in type.CustomAttributes.Where(a => a.AttributeType.Name == "HarmonyPatch" && a.ConstructorArguments.Count == 2))
            {
                var target = (TypeReference)patch.ConstructorArguments[0].Value;
                var name = (string)patch.ConstructorArguments[1].Value;
                Check(problems, target, target.Name + "." + name, () =>
                {
                    List<MethodDefinition> found = target.Resolve()?.Methods.Where(m => m.Name == name).ToList();
                    if (found == null || found.Count != 1) return false; // Several would leave open which one is meant.
                    return type.Methods.Where(m => m.Name == "Prefix" || m.Name == "Postfix").SelectMany(m => m.Parameters)
                        .Where(p => !p.Name.StartsWith("__")).All(p => found[0].Parameters.Any(q => q.Name == p.Name && TypeName(q) == TypeName(p)));
                });
            }

            foreach (MethodDefinition method in type.Methods.Where(m => m.HasBody))
            {
                foreach (Instruction call in method.Body.Instructions)
                {
                    if (!(call.Operand is GenericInstanceMethod access) || access.Name != "FieldRefAccess" || !(call.Previous?.Operand is string name)) continue;
                    TypeReference target = access.GenericArguments[0];
                    Check(problems, target, target.Name + "." + name, () => target.Resolve()?.Fields
                        .Any(f => f.Name == name && f.FieldType.FullName == access.GenericArguments[1].FullName) == true);
                }
            }
        }

        private static string TypeName(ParameterDefinition parameter)
        {
            TypeReference type = parameter.ParameterType;
            return type is ByReferenceType reference ? reference.ElementType.FullName : type.FullName;
        }

        /// <summary>The numbers of our item types are the game's own, and are compiled into both.</summary>
        private static void CheckItemTypes(List<string> problems, ModuleDefinition mod, IAssemblyResolver resolver)
        {
            const string game = "Assembly-CSharp";
            AssemblyNameReference reference = mod.AssemblyReferences.FirstOrDefault(a => a.Name == game);
            if (reference == null) return;
            TypeDefinition theirs;
            try { theirs = resolver.Resolve(reference).MainModule.GetType("Customization/Type"); }
            catch (AssemblyResolutionException) { return; } // Already reported.
            foreach (FieldDefinition ours in mod.GetType("PeakLayers.LayerType").Fields.Where(f => f.HasConstant))
            {
                FieldDefinition field = theirs?.Fields.FirstOrDefault(f => f.Name == ours.Name && f.HasConstant);
                if (field == null || Convert.ToInt64(field.Constant) != Convert.ToInt64(ours.Constant)) problems.Add("Customization.Type." + ours.Name);
            }
        }
    }
}
