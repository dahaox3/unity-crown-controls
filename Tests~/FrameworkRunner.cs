// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Reflection;

internal static class FrameworkRunner
{
    public static int Main()
    {
        try {
            Console.WriteLine("CLR " + Environment.Version);
            var suite = Assembly.LoadFrom("VirtualInputContract.dll");
            var entry = suite.GetType("VirtualInputContract", true).GetMethod("Run");
            return (int)entry.Invoke(null, null);
        } catch(Exception ex) {
            Console.Error.WriteLine(ex.ToString());
            return 2;
        }
    }
}
