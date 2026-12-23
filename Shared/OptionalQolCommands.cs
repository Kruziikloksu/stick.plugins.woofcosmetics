using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Reflection;

namespace StickFight.OptionalIntegration
{
    // No QOL assembly reference: absent QOL must not prevent Mono loading plugin types.
    internal sealed class OptionalQolCommands : IDisposable
    {
        private readonly List<string> names = new List<string>();
        private readonly Action<string> warn;
        private ConstructorInfo constructor;
        private MethodInfo register, unregister;
        internal OptionalQolCommands(Action<string> warn)
        {
            this.warn = warn;
            try
            {
                foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
                {
                    Type command = assembly.GetType("QOL.Command", false);
                    Type chat = assembly.GetType("QOL.ChatCommands", false);
                    if (command == null || chat == null) continue;
                    foreach (ConstructorInfo candidate in command.GetConstructors())
                    {
                        ParameterInfo[] p = candidate.GetParameters();
                        if (p.Length == 5 && p[0].ParameterType == typeof(string) &&
                            typeof(Delegate).IsAssignableFrom(p[1].ParameterType) &&
                            p[2].ParameterType == typeof(int) && p[3].ParameterType == typeof(bool))
                        { constructor = candidate; break; }
                    }
                    register = chat.GetMethod("RegisterCommand", new Type[] { command });
                    unregister = chat.GetMethod("UnregisterCommand", new Type[] { typeof(string) });
                    break;
                }
            }
            catch (Exception ex) { warn("Optional QOL integration unavailable: " + ex.Message); }
        }
        internal void Register(string name, Action action)
        {
            if (constructor == null || register == null || unregister == null) return;
            try
            {
                Type handler = constructor.GetParameters()[1].ParameterType;
                ParameterInfo[] parameters = handler.GetMethod("Invoke").GetParameters();
                ParameterExpression[] args = new ParameterExpression[parameters.Length];
                for (int i = 0; i < args.Length; i++) args[i] = Expression.Parameter(parameters[i].ParameterType, "arg" + i);
                Delegate callback = Expression.Lambda(handler,
                    Expression.Call(Expression.Constant(action), typeof(Action).GetMethod("Invoke")), args).Compile();
                object command = constructor.Invoke(new object[] { name, callback, 0, true, null });
                if (object.Equals(register.Invoke(null, new object[] { command }), true)) names.Add(name);
                else warn("QOL command already registered: " + name);
            }
            catch (Exception ex) { warn("Optional QOL command failed: " + name + ": " + ex.Message); }
        }
        public void Dispose()
        {
            foreach (string name in names)
                try { unregister.Invoke(null, new object[] { name }); }
                catch (Exception ex) { warn("QOL unregister failed: " + name + ": " + ex.Message); }
            names.Clear();
        }
    }
}
