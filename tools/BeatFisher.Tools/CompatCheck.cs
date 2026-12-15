using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;

namespace BeatFisher.Tools
{
    /// <summary>
    /// Checks a built BeatFisher.dll against another game install without starting the game: every type, field and method
    /// it uses must still exist there, and every Affinity / Harmony patch target must still be found. Catches what a game
    /// update breaks at load time (MissingFieldException, MissingMethodException, TypeLoadException, a patch with no target).
    /// It can't see behavior changes, or lookups by string (Shader.Find, transform.Find): those still need a play test.
    /// </summary>
    internal static class CompatCheck
    {
        private static readonly string[] GameFolders = { Path.Combine("Beat Saber_Data", "Managed"), "Libs", "Plugins" };

        public static int Run(string gameDir, string dllPath)
        {
            if (gameDir == null || !Directory.Exists(Path.Combine(gameDir, "Beat Saber_Data", "Managed")))
            {
                Console.WriteLine($"compat needs --game pointing at a Beat Saber install (with Beat Saber_Data/Managed). Got \"{gameDir}\".");
                return 1;
            }
            if (!File.Exists(dllPath))
            {
                Console.WriteLine($"There's no \"{dllPath}\". Build the mod first, or pass --dll.");
                return 1;
            }

            using var resolver = new DefaultAssemblyResolver();
            foreach (string dir in resolver.GetSearchDirectories()) resolver.RemoveSearchDirectory(dir);
            foreach (string dir in GameFolders.Select(f => Path.Combine(gameDir, f)).Where(Directory.Exists))
                resolver.AddSearchDirectory(dir);

            ModuleDefinition module;
            try
            {
                module = ModuleDefinition.ReadModule(dllPath, new ReaderParameters { AssemblyResolver = resolver });
            }
            catch (BadImageFormatException)
            {
                Console.WriteLine($"\"{dllPath}\" isn't a .NET assembly.");
                return 1;
            }
            using var _ = module;
            var scan = new Scan(module);
            scan.Run();

            Console.WriteLine($"Checked {scan.Checked} references and {scan.Patches} patch targets in {Path.GetFileName(dllPath)} against {gameDir}.");
            if (scan.Failures.Count == 0)
            {
                Console.WriteLine("OK: everything resolves.");
                return 0;
            }
            foreach (var failure in scan.Failures.OrderBy(f => f.Key))
                Console.WriteLine($"  {failure.Key}\n      used in {failure.Value}");
            Console.WriteLine($"{scan.Failures.Count} problem(s).");
            return 1;
        }

        private class Scan
        {
            private readonly ModuleDefinition _module;
            public readonly Dictionary<string, string> Failures = new Dictionary<string, string>();
            public int Checked;
            public int Patches;

            public Scan(ModuleDefinition module) => _module = module;

            private bool IsOurs(TypeReference type) => type.Scope?.Name == _module.Name || type.Module == _module && type is TypeDefinition;

            private void Fail(string what, string where)
            {
                if (!Failures.ContainsKey(what)) Failures[what] = where;
            }

            private T Resolve<T>(Func<T> resolve, string what, string where) where T : class
            {
                Checked++;
                try
                {
                    var result = resolve();
                    if (result == null) Fail(what, where);
                    return result;
                }
                catch (AssemblyResolutionException ex)
                {
                    Fail($"assembly missing: {ex.AssemblyReference.Name} (for {what})", where);
                    return null;
                }
            }

            public void Run()
            {
                CheckAttributes(_module.Assembly.CustomAttributes, "assembly attributes");
                foreach (var type in _module.GetTypes())
                {
                    string where = type.FullName;
                    CheckAttributes(type.CustomAttributes, where);
                    CheckPatchTarget(type.CustomAttributes, where);
                    CheckType(type.BaseType, where);
                    foreach (var iface in type.Interfaces) CheckType(iface.InterfaceType, where);
                    foreach (var field in type.Fields)
                    {
                        CheckType(field.FieldType, where);
                        CheckAttributes(field.CustomAttributes, where);
                    }
                    foreach (var property in type.Properties)
                    {
                        CheckType(property.PropertyType, where);
                        CheckAttributes(property.CustomAttributes, where);
                    }
                    foreach (var method in type.Methods) CheckMethodBody(type, method);
                    CheckOverrides(type);
                    CheckImplemented(type);
                }
            }

            private void CheckType(TypeReference type, string where)
            {
                switch (type)
                {
                    case null:
                    case GenericParameter _:
                        return;
                    case GenericInstanceType generic:
                        foreach (var arg in generic.GenericArguments) CheckType(arg, where);
                        CheckType(generic.ElementType, where);
                        return;
                    case TypeSpecification spec:   // arrays, by-ref, pointers
                        CheckType(spec.ElementType, where);
                        return;
                }
                if (IsOurs(type)) return;
                Resolve(type.Resolve, $"type {type.FullName}", where);
            }

            private void CheckMethod(MethodReference method, string where)
            {
                CheckType(method.DeclaringType, where);
                CheckType(method.ReturnType, where);
                foreach (var parameter in method.Parameters) CheckType(parameter.ParameterType, where);
                if (method is GenericInstanceMethod generic)
                    foreach (var arg in generic.GenericArguments) CheckType(arg, where);
                if (!IsOurs(method.DeclaringType))
                    Resolve(method.Resolve, $"method {method.FullName}", where);
            }

            private void CheckField(FieldReference field, string where)
            {
                CheckType(field.DeclaringType, where);
                CheckType(field.FieldType, where);
                if (!IsOurs(field.DeclaringType))
                    Resolve(field.Resolve, $"field {field.FullName}", where);
            }

            private void CheckMethodBody(TypeDefinition type, MethodDefinition method)
            {
                string where = $"{type.FullName}.{method.Name}";
                CheckAttributes(method.CustomAttributes, where);
                CheckType(method.ReturnType, where);
                foreach (var parameter in method.Parameters)
                {
                    CheckType(parameter.ParameterType, where);
                    CheckAttributes(parameter.CustomAttributes, where);
                }
                foreach (var explicitOverride in method.Overrides) CheckMethod(explicitOverride, where);
                CheckPatchTarget(method.CustomAttributes, where);

                if (!method.HasBody) return;
                foreach (var variable in method.Body.Variables) CheckType(variable.VariableType, where);
                foreach (var instruction in method.Body.Instructions)
                {
                    switch (instruction.Operand)
                    {
                        case TypeReference t: CheckType(t, where); break;
                        case MethodReference m: CheckMethod(m, where); break;
                        case FieldReference f: CheckField(f, where); break;
                    }
                }
            }

            private void CheckAttributes(IEnumerable<CustomAttribute> attributes, string where)
            {
                foreach (var attribute in attributes)
                {
                    CheckMethod(attribute.Constructor, where);
                    var values = attribute.ConstructorArguments
                        .Concat(attribute.Properties.Select(p => p.Argument))
                        .Concat(attribute.Fields.Select(f => f.Argument));
                    foreach (var value in values)
                        if (value.Value is TypeReference typeArg) CheckType(typeArg, $"{where} (attribute)");
                }
            }

            /// <summary>[AffinityPatch(typeof(T), "Name", ...)] and [HarmonyPatch(typeof(T), "Name")]: T must still have a member called Name.</summary>
            private void CheckPatchTarget(IEnumerable<CustomAttribute> attributes, string where)
            {
                foreach (var attribute in attributes)
                {
                    string name = attribute.AttributeType.Name;
                    if (name != "AffinityPatchAttribute" && name != "AffinityPatch" && name != "HarmonyPatch") continue;
                    var args = attribute.ConstructorArguments;
                    if (args.Count < 2 || !(args[0].Value is TypeReference targetRef) || !(args[1].Value is string member))
                    {
                        // Split forms ([HarmonyPatch(typeof(T))] on the class, [HarmonyPatch("Name")] on a method) aren't followed
                        Fail($"patch attribute not checked (use the (typeof(T), \"Name\") form, or check it by hand): [{name}] with {args.Count} argument(s)", where);
                        continue;
                    }

                    Patches++;
                    var target = Resolve(targetRef.Resolve, $"patch target type {targetRef.FullName}", where);
                    if (target == null) continue;
                    bool found = Hierarchy(target).Any(t =>
                        t.Methods.Any(m => m.Name == member || m.Name == "get_" + member || m.Name == "set_" + member));
                    if (!found) Fail($"patch target {target.FullName}.{member} doesn't exist", where);
                }
            }

            /// <summary>A method declared "override" (not "new") must still find a virtual method of that name and arity in a base class.</summary>
            private void CheckOverrides(TypeDefinition type)
            {
                var baseType = SafeResolve(type.BaseType);
                if (baseType == null || type.BaseType == null || IsOurs(type.BaseType)) return;
                foreach (var method in type.Methods.Where(m => m.IsVirtual && !m.IsNewSlot))
                {
                    bool found = Hierarchy(baseType).Any(t =>
                        t.Methods.Any(m => m.IsVirtual && m.Name == method.Name && m.Parameters.Count == method.Parameters.Count));
                    if (!found) Fail($"override with no base method: {method.FullName}", type.FullName);
                }
            }

            /// <summary>Game interfaces and abstract classes that gained members would throw TypeLoadException on first use.</summary>
            private void CheckImplemented(TypeDefinition type)
            {
                if (type.IsAbstract || type.IsInterface) return;
                var chain = Hierarchy(type).ToList();
                // Only bodies count as implementations: the abstract declarations themselves sit in this same chain
                var bodies = chain.SelectMany(t => t.Methods).Where(m => !m.IsAbstract).ToList();
                var names = new HashSet<string>(bodies.Select(m => m.Name).Concat(bodies.SelectMany(m => m.Overrides.Select(o => o.Name))));
                bool Has(string name) => names.Contains(name) || names.Any(n => n.EndsWith("." + name, StringComparison.Ordinal));

                foreach (var iface in chain.SelectMany(t => t.Interfaces).Select(i => SafeResolve(i.InterfaceType)).Where(i => i != null && i.Module != _module))
                    foreach (var member in iface.Methods.Where(m => m.IsAbstract && !m.IsStatic && !Has(m.Name)))
                        Fail($"doesn't implement {iface.FullName}.{member.Name}", type.FullName);

                foreach (var baseType in chain.Skip(1).Where(t => t.Module != _module))
                    foreach (var member in baseType.Methods.Where(m => m.IsAbstract && !Has(m.Name)))
                        Fail($"doesn't implement abstract {baseType.FullName}.{member.Name}", type.FullName);
            }

            private static IEnumerable<TypeDefinition> Hierarchy(TypeDefinition type)
            {
                for (var t = type; t != null; t = SafeResolve(t.BaseType))
                    yield return t;
            }

            private static TypeDefinition SafeResolve(TypeReference type)
            {
                if (type == null) return null;
                try { return type.Resolve(); }
                catch (AssemblyResolutionException) { return null; }
            }
        }
    }
}
