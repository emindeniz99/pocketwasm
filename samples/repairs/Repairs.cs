// A function of a finished game that a script or a plugin can answer for: docs/repairs.md. Copy this file into the game.
using System;
using PocketWasm;

namespace LiveGame
{
    /// <summary>One function that can be repaired. A static readonly field, and one line at the start of the function: if (Marks.Price.Takes(out int price, item, level)) return price;</summary>
    public sealed class Repair
    {
        public readonly string Name;
        internal Repairs All;
        internal string By;
        internal Func<object[], object> Answer;
        bool runs,
            ran;

        public Repair(string name)
        {
            Name = name;
        }

        // One for each count of arguments: with params, a call that nobody repairs would make garbage.
        public bool Takes<R>(out R result)
        {
            result = default;
            return Answer != null && Ask(out result);
        }

        public bool Takes<R, A>(out R result, A a)
        {
            result = default;
            return Answer != null && Ask(out result, a);
        }

        public bool Takes<R, A, B>(out R result, A a, B b)
        {
            result = default;
            return Answer != null && Ask(out result, a, b);
        }

        public bool Takes<R, A, B, C>(out R result, A a, B b, C c)
        {
            result = default;
            return Answer != null && Ask(out result, a, b, c);
        }

        bool Ask<R>(out R result, params object[] arguments)
        {
            result = default;
            // Engines have one thread, so another one gets the code of the game.
            if (Environment.CurrentManagedThreadId != All.Thread)
                return false;
            // So does a repair that calls the function.
            if (runs)
            {
                ran = true;
                return false;
            }
            string by = By;
            runs = true;
            ran = false;
            try
            {
                result = To<R>(Answer(arguments));
                return true;
            }
            catch (Exception e)
            {
                All.Fails(by, Name, e);
                // The code of the game ran in the repair already. A function without a result, such as one that pays, does not run twice.
                return ran && typeof(R) == typeof(object);
            }
            finally
            {
                runs = false;
            }
        }

        // Scripts give each number as a long or a double. Convert.ChangeType would do it too, and bring the dates and calendars of .NET into the app, up to 80 KB.
        static R To<R>(object o)
        {
            Type type = typeof(R);
            if (o is R || type == typeof(object))
                return (R)o;
            if (o is long || o is double)
            {
                double d = o is long l ? l : (double)o;
                if (type == typeof(int) && d == (int)d)
                    return (R)(object)(int)d;
                if (type == typeof(long) && d == (long)d)
                    return (R)(object)(long)d;
                if (type == typeof(double))
                    return (R)(object)d;
                if (type == typeof(float))
                    return (R)(object)(float)d;
            }
            throw new InvalidCastException("a repair gave " + (o ?? "nothing") + " for a " + type.Name);
        }
    }

    /// <summary>The functions of a game that can be repaired, and who repairs them now. Scripts have it as repairs.</summary>
    [Guest("repairs")]
    public sealed partial class Repairs
    {
        internal readonly int Thread = Environment.CurrentManagedThreadId;
        readonly Repair[] all;
        ScriptHost scripts;
        string from;

        public Repairs(params Repair[] marks)
        {
            all = marks;
            foreach (Repair one in marks)
            {
                foreach (Repair other in marks)
                    if (other != one && other.Name == one.Name)
                        throw new ArgumentException("two marks are called " + one.Name);
                one.All = this;
            }
        }

        /// <summary>A repair failed: whose, of which function, and why. All repairs of the same one are out.</summary>
        [GuestHidden]
        public Action<string, string, Exception> Failed;

        /// <summary>For scripts, while they load: their global function answers for a function of the game.</summary>
        public void Add(string name, string function)
        {
            ScriptHost engine = scripts;
            if (engine == null)
                throw new InvalidOperationException("repairs.add is for the start of a script");
            Add(from, name, a => engine.Call(function, a));
        }

        /// <summary>answer answers for the function, until TakeOut(by) or its first error.</summary>
        [GuestHidden]
        public void Add(string by, string name, Func<object[], object> answer)
        {
            foreach (Repair one in all)
                if (one.Name == name)
                {
                    if (one.Answer != null)
                        throw new InvalidOperationException(one.By + " repairs " + name + " already");
                    one.By = by;
                    one.Answer = answer;
                    return;
                }
            throw new ArgumentException("this app has no mark " + name);
        }

        /// <summary>Runs a script that calls repairs.add, in an engine for it alone. With an error nothing of it counts.</summary>
        [GuestHidden]
        public void Run(string by, ScriptHost engine, string code)
        {
            scripts = engine;
            from = by;
            try
            {
                engine.Run(code, by);
            }
            catch (Exception e)
            {
                Fails(by, null, e);
            }
            finally
            {
                scripts = null;
            }
        }

        [GuestHidden]
        public void TakeOut(string by)
        {
            foreach (Repair one in all)
                if (one.By == by)
                {
                    one.By = null;
                    one.Answer = null;
                }
        }

        internal void Fails(string by, string name, Exception e)
        {
            TakeOut(by);
            Failed?.Invoke(by, name, e);
        }
    }
}
