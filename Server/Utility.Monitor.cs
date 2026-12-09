/***************************************************************************
 *
 *   RunUO                   : May 1, 2002
 *   portions copyright      : (C) The RunUO Software Team
 *   email                   : info@runuo.com
 *   
 *   Angel Island UO Shards  : March 25, 2004
 *   portions copyright      : (C) 2004-2026 Tomasello Software LLC.
 *   email                   : luke@tomasello.com
 *
 ***************************************************************************/

/***************************************************************************
 *
 *   This program is free software; you can redistribute it and/or modify
 *   it under the terms of the GNU General Public License as published by
 *   the Free Software Foundation; either version 2 of the License, or
 *   (at your option) any later version.
 *
 ***************************************************************************/

/* Server/Utility.Monitor.cs
 * ChangeLog:
 *  12/9/2026, Adam (Admin events)
 *      Add the exception category for staff subscriptions.
 *      Provide value and format overloads for plain Console calls moved to Monitor.
 *  12/8/2026, Adam (Console output)
 *      Move Monitor out of Utility.cs and use one path for colored writes and mirrored log lines.
 *      Restore the color even when a writer fails. Report echo failures without interrupting console output.
 *      Add AdminEvent categories and publish completed lines for admin listeners.
 *  11/29/21, Adam
 *      Add ConsoleOut() methot that accepts a console foreground color.
 *      (restores the old color after the output)
 */

using System;
using System.IO;
using System.Text;

namespace Server
{
    public enum AdminEvent
    {
        General = 0,
        Connections = 1,
        Commands = 2,
        Exception = 3,
    }

    public readonly record struct AdminConsoleLine(AdminEvent Category, string Text, DateTime TimestampUtc);

    public partial class Utility
    {
        public static class Monitor
        {
            public static string? ConsoleOutEcho { get; set; }

            /// <summary>
            /// Raised after a complete message is written. Listeners run on the writing thread and should queue any I/O.
            /// </summary>
            public static event Action<AdminConsoleLine>? LineWritten;

            [ThreadStatic]
            private static bool m_PublishingLine;

            public static void Write(string? text, ConsoleColor color)
            {
                Write(text, (ConsoleColor?)color);
            }

            public static void Write(string? text, ConsoleColor? color = null)
            {
                WriteCore(text, color, newLine: false, error: false);
            }

            public static void WriteValue(object? value)
            {
                Write(FormatValue(value));
            }

            public static void WriteLineValue(object? value)
            {
                WriteLine(FormatValue(value));
            }

            public static void WriteFormat(string format, params object?[]? args)
            {
                Write(FormatArguments(format, args));
            }

            public static void WriteLineFormat(string format, params object?[]? args)
            {
                WriteLine(FormatArguments(format, args));
            }

            private static string FormatArguments(string format, object?[]? args)
            {
                // Console treats a null argument array as one null value.
                return string.Format(Console.Out.FormatProvider, format, args ?? new object?[] { null });
            }

            private static string? FormatValue(object? value)
            {
                return value is IFormattable formattable ? formattable.ToString(null, Console.Out.FormatProvider) : value?.ToString();
            }

            public static void WriteLine(string format, ConsoleColor color, params object?[] args)
            {
                WriteLine(string.Format(format, args), color);
            }

            public static void WriteLine(string? text, ConsoleColor color)
            {
                WriteLine(text, color: (ConsoleColor?)color);
            }

            public static void WriteLine(string? text = null, AdminEvent adminEvent = AdminEvent.General, ConsoleColor? color = null)
            {
                WriteCore(text, color, newLine: true, error: false, adminEvent: adminEvent);
            }

            public static void DebugOut(string? text, ConsoleColor color = ConsoleColor.White)
            {
#if DEBUG
                WriteLine(text, color);
#endif
            }

            public static void DebugOut(string format, ConsoleColor color = ConsoleColor.White, params object?[] args)
            {
#if DEBUG
                WriteLine(format, color, args);
#endif
            }

            public static void ErrorOut(string? text, ConsoleColor color)
            {
                WriteCore(text, color, newLine: true, error: true);
            }

            public static void ErrorOut(string format, ConsoleColor color, params object?[] args)
            {
                ErrorOut(string.Format(format, args), color);
            }

            private static void WriteCore(string? text, ConsoleColor? color, bool newLine, bool error,
                AdminEvent adminEvent = AdminEvent.General)
            {
                lock (m_ConsoleColors)
                {
                    TextWriter output = error ? Console.Error : Console.Out;
                    output.Flush();

                    ConsoleColor? previousColor = color.HasValue ? ChangeColor(color.Value) : null;
                    try
                    {
                        if (newLine)
                            output.WriteLine(text);
                        else
                            output.Write(text);

                        output.Flush();
                    }
                    finally
                    {
                        if (previousColor.HasValue)
                            ChangeColor(previousColor.Value);
                    }

                    if (newLine && ConsoleOutEcho is string path)
                        EchoLine(path, text ?? string.Empty, error);
                }

                if (newLine)
                    PublishLine(text ?? string.Empty, adminEvent);
            }

            private static void PublishLine(string text, AdminEvent adminEvent)
            {
                Action<AdminConsoleLine>? listeners = LineWritten;
                if (listeners == null || m_PublishingLine)
                    return;

                AdminConsoleLine line = new AdminConsoleLine(adminEvent, text, DateTime.UtcNow);
                m_PublishingLine = true;
                try
                {
                    foreach (Action<AdminConsoleLine> listener in listeners.GetInvocationList())
                    {
                        try
                        {
                            listener(line);
                        }
                        catch (Exception ex)
                        {
                            ReportFailure("notify a console listener", ex);
                        }
                    }
                }
                finally
                {
                    m_PublishingLine = false;
                }
            }

            private static ConsoleColor? ChangeColor(ConsoleColor color)
            {
                try
                {
                    // The console can report an invalid foreground color when it has no terminal.
                    ConsoleColor previous = Console.ForegroundColor;
                    if (previous < ConsoleColor.Black || previous > ConsoleColor.White)
                        return null;

                    Console.ForegroundColor = color;
                    return previous;
                }
                catch (Exception ex) when (ex is IOException or ArgumentException or PlatformNotSupportedException)
                {
                    ReportFailure("set the console color", ex);
                    return null;
                }
            }

            private static void EchoLine(string path, string text, bool error)
            {
                try
                {
                    EnsurePath(path);
                    if (error)
                        File.AppendAllLines(path, new[] { text });
                    else
                        File.AppendAllLines(path, new[] { text }, Encoding.UTF8);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
                {
                    ReportFailure("write the console echo", ex);
                }
            }

            private static void ReportFailure(string operation, Exception exception)
            {
                // Use the error stream directly so a failure cannot enter the echo again.
                try
                {
                    Console.Error.WriteLine("Monitor could not {0}. {1}", operation, exception.Message);
                }
                catch (Exception ex) when (ex is IOException or ObjectDisposedException)
                {
                }
            }
        }
    }
}
