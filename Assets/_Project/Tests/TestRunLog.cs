using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace ArHunt.Tests
{
    /// <summary>
    /// Writes the results of a finished test run to a file the verification runner reads. A Play-mode suite
    /// reloads the scripts when it enters Play mode, and a list kept in memory does not outlive that; the test
    /// runner's own result tree does, so the file is written from it when the run ends.
    /// </summary>
    [InitializeOnLoad]
    sealed class TestRunLog : ICallbacks
    {
        public const string Path = "Logs/Verification/test-run.json";

        [Serializable]
        sealed class Entry
        {
            public string name,
                status,
                message,
                stackTrace;
            public double duration;
        }

        [Serializable]
        sealed class Report
        {
            public string status;
            public int total,
                failed;
            public List<Entry> results = new List<Entry>();
            public List<Entry> suiteFailures = new List<Entry>();
        }

        static TestRunLog() => ScriptableObject.CreateInstance<TestRunnerApi>().RegisterCallbacks(new TestRunLog());

        public void RunStarted(ITestAdaptor tests) { }

        public void TestStarted(ITestAdaptor test) { }

        public void TestFinished(ITestResultAdaptor result) { }

        public void RunFinished(ITestResultAdaptor result)
        {
            var report = new Report { status = result.TestStatus.ToString() };
            Collect(result, report);
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path));
            File.WriteAllText(Path, JsonUtility.ToJson(report, true));
        }

        static void Collect(ITestResultAdaptor result, Report report)
        {
            if (result.Test.IsSuite)
            {
                bool childFailed = false;
                foreach (var child in result.Children)
                {
                    Collect(child, report);
                    childFailed |= child.TestStatus == TestStatus.Failed;
                }
                // Parent suites also fail when a child fails. Keep independent setup/teardown errors.
                if (result.TestStatus == TestStatus.Failed && (!childFailed || !string.IsNullOrEmpty(result.StackTrace)))
                {
                    report.suiteFailures.Add(Describe(result));
                    report.failed++;
                }
                return;
            }
            report.total++;
            if (result.TestStatus != TestStatus.Passed)
                report.failed++;
            report.results.Add(Describe(result));
        }

        static Entry Describe(ITestResultAdaptor result) => new Entry
        {
            name = result.Test.FullName,
            status = result.TestStatus.ToString(),
            message = result.Message,
            stackTrace = result.StackTrace,
            duration = result.Duration,
        };
    }
}
