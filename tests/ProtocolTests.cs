using System;
using System.Collections.Generic;
using Jdm11Control.Protocol;

namespace Jdm11Control.Tests
{
    public static class ProtocolTests
    {
        private static int _passed = 0;
        private static int _failed = 0;

        public static void AssertTrue(bool cond, string message)
        {
            if (!cond) throw new Exception("Assertion failed: " + message);
        }

        public static void AssertEqual(object expected, object actual, string message)
        {
            if (expected == null && actual == null) return;
            if (expected == null || !expected.Equals(actual))
                throw new Exception(string.Format("{0}: expected <{1}>, actual <{2}>", message, expected, actual));
        }

        public static void AssertBytesEqual(byte[] expected, byte[] actual, int offset, int length, string message)
        {
            AssertTrue(actual != null && actual.Length >= offset + length, message + " (array too short)");
            for (int i = 0; i < length; i++)
            {
                if (expected[i] != actual[offset + i])
                    throw new Exception(string.Format("{0}: byte[{1}] expected 0x{2:X2}, actual 0x{3:X2}", message, offset + i, expected[i], actual[offset + i]));
            }
        }

        private static void RunTest(string name, Action body)
        {
            try
            {
                body();
                _passed++;
                Console.WriteLine("[PASS] " + name);
            }
            catch (Exception ex)
            {
                _failed++;
                Console.WriteLine("[FAIL] " + name + " -> " + ex.Message);
            }
        }

        private static void Test_DefaultConfigMatchesSpec()
        {
            MouseConfig cfg = Jdm11Constants.CreateDefaultConfig();
            AssertEqual(6, cfg.DpiCount, "DpiCount");
            AssertEqual(1, cfg.DpiIndex, "DpiIndex");
            AssertEqual(3, cfg.ReportRate, "ReportRate");
            AssertEqual(1, cfg.LodValue, "LodValue");
            AssertEqual(8, cfg.KeyRespond, "KeyRespond");
            AssertEqual(10, cfg.SleepLight, "SleepLight");
            int[] expectedDpi = new int[] { 800, 1600, 3600, 6400, 9600, 12000 };
            for (int i = 0; i < 6; i++)
                AssertEqual(expectedDpi[i], cfg.DpiValues[i], "DpiValues[" + i + "]");
        }

        private static void Test_DefaultKeysAndKeycodeLookup()
        {
            MouseKeyMapping[] keys = Jdm11Constants.CreateDefaultMouseKeys();
            AssertEqual(6, keys.Length, "Default key count");
            AssertEqual((byte)32, keys[0].Type, "Left type");
            AssertEqual((byte)1, keys[0].Code1, "Left code1");
            AssertEqual((byte)33, keys[5].Type, "DPI type");
            AssertEqual((byte)85, keys[5].Code1, "DPI code1");
            AssertEqual(40, Jdm11Constants.Default10SlotRawKeys.Length, "Default 10-slot length");
            AssertEqual((byte)4, Jdm11Constants.JsCodeToHidUsage["KeyA"], "KeyA HID usage");
            AssertEqual((byte)224, Jdm11Constants.JsCodeToHidUsage["ControlLeft"], "ControlLeft HID usage");
        }

        public static int Main(string[] args)
        {
            RunTest("Test_DefaultConfigMatchesSpec", Test_DefaultConfigMatchesSpec);
            RunTest("Test_DefaultKeysAndKeycodeLookup", Test_DefaultKeysAndKeycodeLookup);

            Console.WriteLine(string.Format("Summary: {0} passed, {1} failed", _passed, _failed));
            return _failed == 0 ? 0 : 1;
        }
    }
}
