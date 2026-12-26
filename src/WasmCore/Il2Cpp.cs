using System;

namespace Unity.IL2CPP.CompilerServices
{
    // il2cpp looks for an attribute with this name, and leaves a check out in the method that has it.
    enum Option
    {
        NullChecks = 1,
        ArrayBoundsChecks = 2,
    }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
    sealed class Il2CppSetOptionAttribute : Attribute
    {
        public Il2CppSetOptionAttribute(Option option, object value) { }
    }
}
