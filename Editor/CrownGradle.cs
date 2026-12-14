// SPDX-License-Identifier: GPL-3.0-only
#if UNITY_EDITOR && UNITY_ANDROID
using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor.Android;

namespace UnityCrown.Editor
{
    // A local AAR has no POM. Add the same runtime dependencies as the source library.
    public sealed class CrownGradle : IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => 80;
        private static readonly Encoding Utf8 = new UTF8Encoding(false);
        private const string Start = "// unity-crown-controls:begin";
        private const string End = "// unity-crown-controls:end";
        private const string Block = Start + @"
dependencies {
    implementation 'androidx.appcompat:appcompat:1.6.1'
    implementation 'androidx.core:core-ktx:1.9.0'
    implementation 'com.google.code.gson:gson:2.11.0'
    implementation 'org.jetbrains.kotlin:kotlin-stdlib:2.1.0'
}
" + End;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string build = Path.Combine(path, "build.gradle");
            string text = File.ReadAllText(build);
            int first = text.IndexOf(Start, StringComparison.Ordinal);
            if (first < 0) text = text.TrimEnd() + "\n\n" + Block + "\n";
            else
            {
                int last = text.IndexOf(End, first, StringComparison.Ordinal);
                if (last < 0) throw new InvalidDataException("Unclosed Unity Crown dependency block in " + build);
                text = text.Substring(0, first) + Block + text.Substring(last + End.Length);
            }
            File.WriteAllText(build, text, Utf8);

            string props = Path.Combine(path, "..", "gradle.properties");
            string previous = File.Exists(props) ? File.ReadAllText(props) : "";
            var flag = new Regex(@"(?m)^[ \t]*android\.useAndroidX[ \t]*[:=][^\r\n]*");
            const string value = "android.useAndroidX=true";
            string next = flag.IsMatch(previous) ? flag.Replace(previous, value) : previous.TrimEnd() + "\n" + value + "\n";
            if (previous != next) File.WriteAllText(props, next, Utf8);
        }
    }
}
#endif
