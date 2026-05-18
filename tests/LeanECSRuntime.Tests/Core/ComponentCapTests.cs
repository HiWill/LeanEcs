using System;
using LeanECS;
using Xunit;

namespace LeanECS.Tests.Core;

public class ComponentCapTests
{
    private static int RemainingSlots => ComponentRegistry.MaxComponentTypes - ComponentRegistry.NextComponentId;

    [Fact]
    public void Register128Components_LastSucceeds()
    {
        int remaining = RemainingSlots;
        for (int i = 0; i < remaining; i++)
        {
            CreateDynamicType($"DynComp{i}");
        }
    }

    [Fact]
    public void Register129Components_Throws()
    {
        int remaining = RemainingSlots;
        if (remaining > 0)
        {
            for (int i = 0; i < remaining; i++)
            {
                CreateDynamicType($"CapComp{i}");
            }
        }
        Assert.Throws<InvalidOperationException>(() =>
        {
            CreateDynamicType($"CapComp{remaining}");
        });
    }

    [Fact]
    public void SpawnWithComponent_AfterManyRegistrations_Works()
    {
        int toRegister = Math.Min(RemainingSlots - 8, 120);
        for (int i = 0; i < toRegister; i++)
        {
            CreateDynamicType($"BulkReg{i}");
        }

        var world = new World();
        var e = world.Spawn();
        world.AddComponent(e, new Position(42, 42));
        Assert.Equal(42f, world.GetComponent<Position>(e).X);
    }

    private static Type CreateDynamicType(string name)
    {
        var assembly = System.Reflection.Emit.AssemblyBuilder.DefineDynamicAssembly(
            new System.Reflection.AssemblyName("DynamicComps"),
            System.Reflection.Emit.AssemblyBuilderAccess.Run);
        var module = assembly.DefineDynamicModule("Main");
        var typeBuilder = module.DefineType(name,
            System.Reflection.TypeAttributes.Public | System.Reflection.TypeAttributes.SequentialLayout,
            typeof(ValueType));
        typeBuilder.DefineField("Value", typeof(int), System.Reflection.FieldAttributes.Public);
        var type = typeBuilder.CreateTypeInfo()!.AsType();

        var registerMethod = typeof(ComponentRegistry)
            .GetMethod("Register", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)?
            .MakeGenericMethod(type);
        try { registerMethod!.Invoke(null, null); }
        catch (System.Reflection.TargetInvocationException ex) { throw ex.InnerException!; }

        return type;
    }
}
