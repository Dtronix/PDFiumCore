using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace PDFiumCoreBindingsGenerator
{
    /// <summary>
    /// Corrects what CppSharp cannot express in the bindings it generates.
    ///
    /// The bindings are generated once, on 64-bit Linux, where the C types "unsigned long" and "size_t" both become
    /// "ulong". Both are 32 bits wide in a 32-bit process, so passing 64 bits shifts every argument behind them.
    /// They are passed as "nuint" instead. The public methods keep "ulong".
    /// On 64-bit Windows "unsigned long" is 32 bits wide too, but takes a whole register or stack slot as an argument.
    /// Where native code writes one through a pointer, it leaves the upper half as it was, which is corrected afterwards.
    ///
    /// Callbacks are kept alive by the object they are set on. Native code only has a pointer to them, which the
    /// garbage collector does not see.
    /// </summary>
    static class BindingsPostProcessor
    {
        private const string PointerForDelegate = "Marshal.GetFunctionPointerForDelegate(";

        // Structures whose "unsigned long" fields are read and written by hand-written code in the PDFiumCore project.
        private static readonly string[] HandWrittenLayouts = { "FPDF_COLORSCHEME_" };

        // Fields which may be "nuint": on 64-bit Windows, padding follows the 32 bits that native code reads.
        private static readonly string[] NativeSizedFields = { "FPDF_FILEACCESS.m_FileLen" };

        private static readonly Regex ULongValue = new Regex(@"\bulong\b(?!\*)");
        private static readonly Regex ClassDeclaration = new Regex(@"^    public unsafe partial class (\w+)");
        private static readonly Regex Field = new Regex(@"^\s+internal (?:fixed )?ulong (\w+)");
        private static readonly Regex CallbackSetter = new Regex(
            @"^(\s+)\(\(__Internal\*\)__Instance\)->(\w+) = value == null \? .*" + Regex.Escape(PointerForDelegate) + @"value\);$");

        public static string Process(string source)
        {
            var lines = source.Replace("\r\n", "\n").Split('\n');
            var classesWithCallbacks = FindClassesWithCallbacks(lines);
            var output = new StringBuilder(source.Length + 16384);
            var className = "";
            var methodName = "";
            var sizeParameters = new List<string>();
            var writtenParameters = new List<string>();

            foreach (var original in lines)
            {
                var line = original;
                var trimmed = line.TrimStart();

                if (trimmed.StartsWith("//"))
                {
                    output.Append(line).Append('\n');
                    continue;
                }

                // "long" is known only as an integer which native code writes through a pointer.
                if (Regex.IsMatch(line, @"(?<!\bref )\blong\b(?!\*)"))
                    throw Unexpected("a signed 64-bit integer", line);

                var classMatch = ClassDeclaration.Match(line);
                if (classMatch.Success)
                    className = classMatch.Groups[1].Value;

                if (line.Contains(" static extern "))
                {
                    line = ULongValue.Replace(line, "nuint");
                }
                else if (line.Contains(" unsafe delegate "))
                {
                    line = ProcessDelegate(line);
                }
                else if (trimmed.StartsWith("public static ") && line.EndsWith(")"))
                {
                    var parameters = SplitParameters(line, out var start, out _);
                    sizeParameters = parameters
                        .Where(p => p.StartsWith("ulong "))
                        .Select(p => p.Substring("ulong ".Length))
                        .ToList();
                    writtenParameters = parameters
                        .Where(p => p.StartsWith("ref ulong ") || p.StartsWith("ref long "))
                        .Select(p => p.Split(' ').Last())
                        .ToList();
                    methodName = line.Substring(0, start - 1).Split(' ').Last();
                }
                else if (line.Contains("__Internal.") && line.EndsWith(");"))
                {
                    foreach (var parameter in sizeParameters)
                    {
                        // Only whole arguments: the name has to stand between a parenthesis or comma on both sides.
                        var argument = new Regex(@"(?<=[(,] ?)" + Regex.Escape(parameter) + @"(?=[,)])");
                        if (argument.Matches(line).Count != 1)
                            throw Unexpected("no single argument " + parameter, line);

                        line = argument.Replace(line, "(nuint)" + parameter);
                    }

                    var indent = original.Substring(0, original.Length - trimmed.Length);
                    foreach (var parameter in writtenParameters)
                        line += "\n" + indent + parameter + " = global::PDFiumCore.NativeIntegers.Normalize(" + parameter + ");";

                    sizeParameters.Clear();
                    writtenParameters.Clear();
                }

                line = ProcessField(line, className);

                var setter = CallbackSetter.Match(line);
                if (setter.Success)
                {
                    output.Append(setter.Groups[1].Value)
                        .Append("__callbacks[\"").Append(setter.Groups[2].Value).Append("\"] = value;\n");
                }
                else if (line.Contains(PointerForDelegate))
                {
                    // A method taking a callback, which native code keeps until the method is called again.
                    line = Regex.Replace(line, Regex.Escape(PointerForDelegate) + @"(\w+)\)",
                        "global::PDFiumCore.NativeCallbacks.KeepAlive(\"" + methodName + "\", $1)");
                    if (line.Contains(PointerForDelegate))
                        throw Unexpected("a callback", line);
                }

                output.Append(line).Append('\n');

                if (!classesWithCallbacks.Contains(className))
                    continue;

                if (trimmed == "protected bool __ownsNativeInstance;")
                {
                    output.Append('\n')
                        .Append("        // Native code calls these through a pointer, which does not keep them alive.\n")
                        .Append("        private global::System.Collections.Generic.Dictionary<string, global::System.Delegate> __callbacks =\n")
                        .Append("            new global::System.Collections.Generic.Dictionary<string, global::System.Delegate>();\n");
                }
                else if (trimmed.StartsWith("*((global::PDFiumCore." + className + ".__Internal*) __Instance) = ") && trimmed.Contains("_0.__Instance"))
                {
                    output.Append("            __callbacks = new global::System.Collections.Generic.Dictionary<string, global::System.Delegate>(_0.__callbacks);\n");
                }
            }

            // The last line ended the file and was not followed by a line break.
            output.Length--;
            return output.ToString();
        }

        private static HashSet<string> FindClassesWithCallbacks(string[] lines)
        {
            var classes = new HashSet<string>();
            var className = "";
            foreach (var line in lines)
            {
                var match = ClassDeclaration.Match(line);
                if (match.Success)
                    className = match.Groups[1].Value;
                if (CallbackSetter.IsMatch(line))
                    classes.Add(className);
            }

            return classes;
        }

        private static string ProcessField(string line, string className)
        {
            var field = Field.Match(line);
            if (field.Success && !HandWrittenLayouts.Contains(className))
            {
                // Its size would be wrong on Windows, and everything behind it in the wrong place.
                if (!NativeSizedFields.Contains(className + "." + field.Groups[1].Value))
                    throw Unexpected("an unsigned long or size_t field in " + className, line);

                return ULongValue.Replace(line, "nuint");
            }

            foreach (var name in NativeSizedFields.Where(f => f.StartsWith(className + ".")))
            {
                var assignment = "->" + name.Substring(className.Length + 1) + " = value;";
                line = line.Replace(assignment, assignment.Replace("= value", "= (nuint) value"));
            }

            return line;
        }

        private static string ProcessDelegate(string line)
        {
            var parameters = SplitParameters(line, out var start, out var end);

            // From the fifth on, arguments are on the stack on 64-bit Windows, where only 32 bits of the slot are written.
            for (var i = 0; i < parameters.Count; i++)
                parameters[i] = ULongValue.Replace(parameters[i], i < 4 ? "nuint" : "uint");

            return ULongValue.Replace(line.Substring(0, start), "nuint") + string.Join(", ", parameters) + line.Substring(end);
        }

        /// <summary>
        /// Gets the parameters of a declaration, which ends with the closing parenthesis of its parameter list.
        /// </summary>
        private static List<string> SplitParameters(string line, out int start, out int end)
        {
            end = line.LastIndexOf(')');
            var depth = 0;
            start = end;
            do
            {
                if (line[start] == ')') depth++;
                if (line[start] == '(') depth--;
                start--;
            } while (depth > 0);

            start += 2;
            var parameters = new List<string>();
            var from = start;
            for (var i = start; i <= end; i++)
            {
                if (line[i] == '(' || line[i] == '[') depth++;
                if (i < end && (line[i] == ')' || line[i] == ']')) depth--;
                if (i != end && (line[i] != ',' || depth != 0))
                    continue;

                parameters.Add(line.Substring(from, i - from).Trim());
                from = i + 1;
            }

            return parameters;
        }

        private static Exception Unexpected(string what, string line)
        {
            return new InvalidOperationException(
                $"The bindings contain {what}, which {nameof(BindingsPostProcessor)} does not know how to handle: {line.Trim()}");
        }
    }
}
