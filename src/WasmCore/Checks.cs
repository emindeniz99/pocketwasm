using System;
using Unity.IL2CPP.CompilerServices;

// The core leaves it to C# to refuse a place outside of an array, and that is the wall around the memory of a module. Unity builds WebGL without these checks unless a game changes "Enable Exceptions", and other platforms with them.
// These lines ask for them in each build, for all classes, functions and lambdas of the assembly. An attribute on a class does not reach the classes in it, so a lambda would have no check. test/il2cpp.sh with CHECKS=off runs the tests in such a build.
[assembly: Il2CppSetOption(Option.NullChecks, true)]
[assembly: Il2CppSetOption(Option.ArrayBoundsChecks, true)]

namespace Unity.IL2CPP.CompilerServices
{
    // il2cpp knows the attribute by this name, and looks at nothing else. It is not public, because a game or another package can have its own.
    enum Option
    {
        NullChecks = 1,
        ArrayBoundsChecks = 2,
        DivideByZeroChecks = 3,
    }

    [AttributeUsage(
        AttributeTargets.Assembly | AttributeTargets.Struct | AttributeTargets.Class | AttributeTargets.Method,
        AllowMultiple = true
    )]
    sealed class Il2CppSetOptionAttribute : Attribute
    {
        public Option Option { get; }
        public object Value { get; }

        public Il2CppSetOptionAttribute(Option option, object value)
        {
            Option = option;
            Value = value;
        }
    }
}
