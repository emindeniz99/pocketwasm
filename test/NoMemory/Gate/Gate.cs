using System;

/// <summary>Rewrite puts a call of this before each place of the core that asks for an array, so that the n-th one can fail.</summary>
public static class Gate
{
    /// <summary>Which one fails, counted from now on. Less than 0: none.</summary>
    [ThreadStatic]
    public static int Left;

    /// <summary>How many were asked for since somebody set it to 0.</summary>
    [ThreadStatic]
    public static int Asked;

    public static void Pass()
    {
        Asked++;
        if (Left > 0 && --Left == 0)
        {
            Left = -1;
            throw new OutOfMemoryException("the test let this one fail");
        }
    }
}
