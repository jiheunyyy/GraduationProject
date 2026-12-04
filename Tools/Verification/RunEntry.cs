using System;
using System.Reflection;
using System.Threading.Tasks;

// Runs one verification entry of the test assembly by name, for the entries that are not in a suite:
//   unity command run_script --file Tools/Verification/RunEntry.cs --entry RunEntry.Run --args '[\"VerifyHuntModel.Facing\"]'
// The entries are compiled with the project (Assets/_Project/Tests/Verification); a Play-mode entry needs the
// editor playing the game's scene, as its source says.
public static class RunEntry
{
    public static async Task<object> Run(string entry)
    {
        var parts = (entry ?? "").Split('.');
        if (parts.Length != 2)
            throw new ArgumentException("An entry is written Class.Method, for example VerifyHuntModel.Facing.");
        var type = Type.GetType(parts[0] + ", ArHunt.Tests");
        if (type == null)
            throw new ArgumentException("No verification class named " + parts[0] + " in ArHunt.Tests.");
        var method = type.GetMethod(parts[1], BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null);
        if (method == null)
            throw new ArgumentException(parts[0] + " has no public static entry named " + parts[1] + ".");
        object result;
        try
        {
            result = method.Invoke(null, null);
        }
        catch (TargetInvocationException e) when (e.InnerException != null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e.InnerException).Throw();
            throw;
        }
        if (result is Task task)
        {
            await task;
            result = task.GetType().GetProperty("Result")?.GetValue(task);
        }
        return result;
    }
}
