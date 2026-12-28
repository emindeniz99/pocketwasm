#if ENABLE_IL2CPP
// Unity has it. il2cpp looks for the name, and makes a function for C out of what it marks.
namespace AOT
{
    sealed class MonoPInvokeCallbackAttribute : System.Attribute
    {
        public MonoPInvokeCallbackAttribute(System.Type type) { }
    }
}
#endif
