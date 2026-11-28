using System.Reflection;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Mono.Cecil.Rocks;
using MonoMod.Utils;
using MethodAttributes = Mono.Cecil.MethodAttributes;
using ParameterAttributes = Mono.Cecil.ParameterAttributes;

namespace Marioalexsan.PerfectGuard.Preloader;

public static class PerfectGuardPreloader
{
    public struct RegisteredDelegate
    {
        public Type ComponentType;
        public string FunctionFullName;
        public string RemoteCallType;
        public Delegate Func;
        public bool RequiresAuthority;
    }
    
    public const string AssemblyCSharp = "Assembly-CSharp.dll";
    public const string Mirror = "Mirror.dll";

    public static List<RegisteredDelegate> Delegates { get; } = [];
    public static event EventHandler<RegisteredDelegate>? DelegateAdded;
    
    public static IEnumerable<string> TargetDLLs { get; } = [
        Mirror,
        AssemblyCSharp
    ];

    public static void Patch(AssemblyDefinition assembly)
    {
        Action<AssemblyDefinition>? patchMethod = assembly.MainModule.Name switch
        {
            Mirror => PatchMirror,
            AssemblyCSharp => PatchAtlyss,
            _ => null
        };

        patchMethod?.Invoke(assembly);
    }

    private static void PatchAtlyss(AssemblyDefinition assembly)
    {
        TryAddOnDestroy(assembly, "Player");
        TryAddOnDestroy(assembly, "Net_ItemObject");
    }

    private static void TryAddOnDestroy(AssemblyDefinition assembly, string type)
    {
        var theType = assembly.MainModule.GetType(type);
        if (theType.Methods.FirstOrDefault(x => x.Name == "OnDestroy") == null)
        {
            var onDestroy = new MethodDefinition(
                "OnDestroy",
                MethodAttributes.Private,
                assembly.MainModule.TypeSystem.Void);
            onDestroy.Body.Instructions.Add(Instruction.Create(OpCodes.Ret));
            theType.Methods.Add(onDestroy);
        }
    }

    private static void PatchMirror(AssemblyDefinition assembly)
    {
        var remoteCallType = assembly.MainModule
            .GetType("Mirror.RemoteCalls.RemoteCallType");
        var registerDelegate = assembly.MainModule
            .GetType("Mirror.RemoteCalls.RemoteProcedureCalls")
            .GetMethods()
            .FirstOrDefault(x => x.Name == "RegisterDelegate");

        if (registerDelegate == null)
            throw new InvalidOperationException("Could not find Mirror.RemoteCalls.RemoteProcedureCalls.RegisterDelegate!");
        
        var objectToString = assembly.MainModule.ImportReference(
            typeof(object).GetMethod(nameof(ToString), BindingFlags.Public | BindingFlags.Instance));
        var onRegisterDelegate = assembly.MainModule.ImportReference(
            typeof(PerfectGuardPreloader).GetMethod(nameof(OnRegisterDelegate),
            BindingFlags.NonPublic | BindingFlags.Static));
        
        // Captures registrations for RPCs and Commands
        // Needs to be done in the preloader since it almost always happens within .cctrs
        registerDelegate.Body.Instructions.InsertRange(0, [
            Instruction.Create(OpCodes.Ldarg_0),
            Instruction.Create(OpCodes.Ldarg_1),
            Instruction.Create(OpCodes.Ldarg_2),
            Instruction.Create(OpCodes.Box, remoteCallType),
            Instruction.Create(OpCodes.Callvirt, objectToString),
            Instruction.Create(OpCodes.Ldarg_3),
            Instruction.Create(OpCodes.Ldarg_S, registerDelegate.Parameters.First(x => x.Name == "cmdRequiresAuthority")),
            Instruction.Create(OpCodes.Call, onRegisterDelegate)
        ]);
    }

    private static void OnRegisterDelegate(Type componentType, string functionFullName, string remoteCallType, Delegate func, bool requiresAuthority)
    {
        var delegateInfo = new RegisteredDelegate()
        {
            ComponentType = componentType,
            FunctionFullName = functionFullName,
            RemoteCallType = remoteCallType,
            Func = func,
            RequiresAuthority = requiresAuthority
        };
        DelegateAdded?.Invoke(null, delegateInfo);
        Delegates.Add(delegateInfo);
    }
}