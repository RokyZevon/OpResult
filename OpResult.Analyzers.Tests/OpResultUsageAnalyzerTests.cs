namespace OpResult.Analyzers.Tests;

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Xunit;

public sealed class OpResultUsageAnalyzerTests
{
    [Fact]
    public async Task EmptyMethod_DoesNotReportDiagnostics()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var user = new User(1);
            _ = user;
            """);

        Assert.Empty(diagnostics);
    }

    [Fact]
    public async Task UnguardedValueAccess_ReportsDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: false);
            _ = result.Value;
            """);

        AnalyzerTestHost.AssertDiagnostic(diagnostics, DiagnosticIds.UnguardedValueAccess);
    }

    [Fact]
    public async Task UnguardedValueAccess_WithValueTypePayload_ReportsDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadNumber(found: false);
            _ = result.Value;
            """);

        AnalyzerTestHost.AssertDiagnostic(diagnostics, DiagnosticIds.UnguardedValueAccess);
    }

    [Fact]
    public async Task UnguardedErrorAccess_ReportsDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: true);
            _ = result.Error;
            """);

        AnalyzerTestHost.AssertDiagnostic(diagnostics, DiagnosticIds.UnguardedErrorAccess);
    }

    [Fact]
    public async Task ValueAccess_InsideIsOkBranch_DoesNotReportDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: true);
            if (result.IsOk)
            {
                _ = result.Value;
            }
            """);

        AnalyzerTestHost.AssertNoDiagnostic(diagnostics, DiagnosticIds.UnguardedValueAccess);
    }

    [Fact]
    public async Task ValueAccess_InsideNegatedIsErrBranch_DoesNotReportDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: true);
            if (!result.IsErr)
            {
                _ = result.Value;
            }
            """);

        AnalyzerTestHost.AssertNoDiagnostic(diagnostics, DiagnosticIds.UnguardedValueAccess);
    }

    [Fact]
    public async Task ValueAccess_InsideCompoundIsOkBranch_DoesNotReportDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var user = new User(1);
            var result = LoadUser(found: true);
            if (result.IsOk && user.Id > 0)
            {
                _ = result.Value;
            }
            """);

        AnalyzerTestHost.AssertNoDiagnostic(diagnostics, DiagnosticIds.UnguardedValueAccess);
    }

    [Fact]
    public async Task ValueAccess_InsideRightSideCompoundIsOkBranch_DoesNotReportDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var user = new User(1);
            var result = LoadUser(found: true);
            if (user.Id > 0 && result.IsOk)
            {
                _ = result.Value;
            }
            """);

        AnalyzerTestHost.AssertNoDiagnostic(diagnostics, DiagnosticIds.UnguardedValueAccess);
    }

    [Fact]
    public async Task ValueAccess_InsideShortCircuitConditionAfterIsOk_DoesNotReportDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: true);
            if (result.IsOk && result.Value.Id > 0)
            {
            }
            """);

        AnalyzerTestHost.AssertNoDiagnostic(diagnostics, DiagnosticIds.UnguardedValueAccess);
    }

    [Fact]
    public async Task ErrorAccess_InsideShortCircuitConditionAfterIsOkFalseBranch_DoesNotReportDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: false);
            if (result.IsOk || result.Error.Message.Length > 0)
            {
            }
            """);

        AnalyzerTestHost.AssertNoDiagnostic(diagnostics, DiagnosticIds.UnguardedErrorAccess);
    }

    [Fact]
    public async Task ValueAccess_InsideShortCircuitConditionAfterRefMutation_ReportsDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: true);
            if (result.IsOk && Replace(ref result) && result.Value.Id > 0)
            {
            }

            bool Replace(ref global::OpResult.OpResult<User> target)
            {
                target = LoadUser(found: false);
                return true;
            }
            """);

        AnalyzerTestHost.AssertDiagnostic(diagnostics, DiagnosticIds.UnguardedValueAccess);
    }

    [Fact]
    public async Task ValueAccess_InsideNonShortCircuitAndCondition_ReportsDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: true);
            if (result.IsOk & result.Value.Id > 0)
            {
            }
            """);

        AnalyzerTestHost.AssertDiagnostic(diagnostics, DiagnosticIds.UnguardedValueAccess);
    }

    [Fact]
    public async Task ErrorAccess_InsideNonShortCircuitOrCondition_ReportsDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: false);
            if (result.IsOk | result.Error.Message.Length > 0)
            {
            }
            """);

        AnalyzerTestHost.AssertDiagnostic(diagnostics, DiagnosticIds.UnguardedErrorAccess);
    }

    [Fact]
    public async Task ValueAccess_InsidePartialOrBranch_ReportsDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var user = new User(1);
            var result = LoadUser(found: true);
            if (result.IsOk || user.Id > 0)
            {
                _ = result.Value;
            }
            """);

        AnalyzerTestHost.AssertDiagnostic(diagnostics, DiagnosticIds.UnguardedValueAccess);
    }

    [Fact]
    public async Task ErrorAccess_InsideOrBranchWithPartialTrueProof_ReportsDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var flag = false;
            var result = LoadUser(found: true);
            if ((result.IsOk || flag) || result.IsErr)
            {
                _ = result.Error;
            }
            """);

        AnalyzerTestHost.AssertDiagnostic(diagnostics, DiagnosticIds.UnguardedErrorAccess);
    }

    [Fact]
    public async Task ValueAccess_InsideExplicitIsOkTrueBranch_DoesNotReportDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: true);
            if (result.IsOk == true)
            {
                _ = result.Value;
            }
            """);

        AnalyzerTestHost.AssertNoDiagnostic(diagnostics, DiagnosticIds.UnguardedValueAccess);
    }

    [Fact]
    public async Task ValueAccess_InsideExplicitIsErrFalseBranch_DoesNotReportDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: true);
            if (result.IsErr == false)
            {
                _ = result.Value;
            }
            """);

        AnalyzerTestHost.AssertNoDiagnostic(diagnostics, DiagnosticIds.UnguardedValueAccess);
    }

    [Fact]
    public async Task ValueAccess_InsideExplicitIsOkNotFalseBranch_DoesNotReportDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: true);
            if (result.IsOk != false)
            {
                _ = result.Value;
            }
            """);

        AnalyzerTestHost.AssertNoDiagnostic(diagnostics, DiagnosticIds.UnguardedValueAccess);
    }

    [Fact]
    public async Task ValueAccess_InsideExplicitIsErrNotTrueBranch_DoesNotReportDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: true);
            if (result.IsErr != true)
            {
                _ = result.Value;
            }
            """);

        AnalyzerTestHost.AssertNoDiagnostic(diagnostics, DiagnosticIds.UnguardedValueAccess);
    }

    [Fact]
    public async Task ValueAccess_InsidePropertyPatternIsOkBranch_DoesNotReportDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: true);
            if (result is { IsOk: true })
            {
                _ = result.Value;
            }
            """);

        AnalyzerTestHost.AssertNoDiagnostic(diagnostics, DiagnosticIds.UnguardedValueAccess);
    }

    [Fact]
    public async Task ErrorAccess_InsideElseOfPropertyPatternIsOkBranch_DoesNotReportDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: false);
            if (result is { IsOk: true })
            {
            }
            else
            {
                _ = result.Error;
            }
            """);

        AnalyzerTestHost.AssertNoDiagnostic(diagnostics, DiagnosticIds.UnguardedErrorAccess);
    }

    [Fact]
    public async Task ValueAccess_InsidePatternIsErrFalseBranch_DoesNotReportDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: true);
            if (result.IsErr is false)
            {
                _ = result.Value;
            }
            """);

        AnalyzerTestHost.AssertNoDiagnostic(diagnostics, DiagnosticIds.UnguardedValueAccess);
    }

    [Fact]
    public async Task ErrorAccess_InsideExplicitIsErrTrueBranch_DoesNotReportDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: false);
            if (result.IsErr == true)
            {
                _ = result.Error;
            }
            """);

        AnalyzerTestHost.AssertNoDiagnostic(diagnostics, DiagnosticIds.UnguardedErrorAccess);
    }

    [Fact]
    public async Task ErrorAccess_InsideExplicitTrueEqualsIsErrBranch_DoesNotReportDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: false);
            if (true == result.IsErr)
            {
                _ = result.Error;
            }
            """);

        AnalyzerTestHost.AssertNoDiagnostic(diagnostics, DiagnosticIds.UnguardedErrorAccess);
    }

    [Fact]
    public async Task ErrorAccess_InsideExplicitIsOkFalseBranch_DoesNotReportDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: false);
            if (result.IsOk == false)
            {
                _ = result.Error;
            }
            """);

        AnalyzerTestHost.AssertNoDiagnostic(diagnostics, DiagnosticIds.UnguardedErrorAccess);
    }

    [Fact]
    public async Task ValueAccess_AfterReassignmentInsideIsOkBranch_ReportsDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: true);
            if (result.IsOk)
            {
                result = LoadUser(found: false);
                _ = result.Value;
            }
            """);

        AnalyzerTestHost.AssertDiagnostic(diagnostics, DiagnosticIds.UnguardedValueAccess);
    }

    [Fact]
    public async Task ValueAccess_AfterOutArgumentMutationInsideIsOkBranch_ReportsDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: true);
            if (result.IsOk)
            {
                Replace(out result);
                _ = result.Value;
            }

            void Replace(out global::OpResult.OpResult<User> target)
            {
                target = LoadUser(found: false);
            }
            """);

        AnalyzerTestHost.AssertDiagnostic(diagnostics, DiagnosticIds.UnguardedValueAccess);
    }

    [Fact]
    public async Task ValueAccess_AfterRefArgumentMutationInsideIsOkBranch_ReportsDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: true);
            if (result.IsOk)
            {
                Replace(ref result);
                _ = result.Value;
            }

            void Replace(ref global::OpResult.OpResult<User> target)
            {
                target = LoadUser(found: false);
            }
            """);

        AnalyzerTestHost.AssertDiagnostic(diagnostics, DiagnosticIds.UnguardedValueAccess);
    }

    [Fact]
    public async Task ValueAccess_AfterRefArgumentMutationInCondition_ReportsDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: true);
            if (result.IsOk && Replace(ref result))
            {
                _ = result.Value;
            }

            bool Replace(ref global::OpResult.OpResult<User> target)
            {
                target = LoadUser(found: false);
                return true;
            }
            """);

        AnalyzerTestHost.AssertDiagnostic(diagnostics, DiagnosticIds.UnguardedValueAccess);
    }

    [Fact]
    public async Task ValueAccess_AfterCapturedRightSideLambdaWrite_DoesNotReportDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: true);
            if (result.IsOk && Register(() => { result = LoadUser(found: false); }))
            {
                _ = result.Value;
            }

            bool Register(global::System.Action callback)
            {
                _ = callback;
                return true;
            }
            """);

        AnalyzerTestHost.AssertNoDiagnostic(diagnostics, DiagnosticIds.UnguardedValueAccess);
    }

    [Fact]
    public async Task ValueAccess_AfterLeftSideMutationAndRightSideIsOkGuard_DoesNotReportDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: false);
            if (Replace(ref result) && result.IsOk)
            {
                _ = result.Value;
            }

            bool Replace(ref global::OpResult.OpResult<User> target)
            {
                target = LoadUser(found: true);
                return true;
            }
            """);

        AnalyzerTestHost.AssertNoDiagnostic(diagnostics, DiagnosticIds.UnguardedValueAccess);
    }

    [Fact]
    public async Task ValueAccess_AfterLeftSideMutationAndRightSideIsErrEarlyReturn_DoesNotReportDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: true);
            if (Replace(ref result) || result.IsErr)
            {
                return;
            }

            _ = result.Value;

            bool Replace(ref global::OpResult.OpResult<User> target)
            {
                target = LoadUser(found: true);
                return false;
            }
            """);

        AnalyzerTestHost.AssertNoDiagnostic(diagnostics, DiagnosticIds.UnguardedValueAccess);
    }

    [Fact]
    public async Task ValueAccess_AfterDeconstructionAssignmentInsideIsOkBranch_ReportsDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: true);
            if (result.IsOk)
            {
                (result, _) = (LoadUser(found: false), 0);
                _ = result.Value;
            }
            """);

        AnalyzerTestHost.AssertDiagnostic(diagnostics, DiagnosticIds.UnguardedValueAccess);
    }

    [Fact]
    public async Task ValueAccess_InsideLambdaWithinIsOkBranch_ReportsDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: true);
            if (result.IsOk)
            {
                global::System.Action action = () => _ = result.Value;
                action();
            }
            """);

        AnalyzerTestHost.AssertDiagnostic(diagnostics, DiagnosticIds.UnguardedValueAccess);
    }

    [Fact]
    public async Task ValueAccess_InsideLocalFunctionWithinIsOkBranch_ReportsDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: true);
            if (result.IsOk)
            {
                void ReadValue() => _ = result.Value;
                ReadValue();
            }
            """);

        AnalyzerTestHost.AssertDiagnostic(diagnostics, DiagnosticIds.UnguardedValueAccess);
    }

    [Fact]
    public async Task ErrorAccess_InsideIsErrBranch_DoesNotReportDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: false);
            if (result.IsErr)
            {
                _ = result.Error;
            }
            """);

        AnalyzerTestHost.AssertNoDiagnostic(diagnostics, DiagnosticIds.UnguardedErrorAccess);
    }

    [Fact]
    public async Task ErrorAccess_InsideNegatedIsOkBranch_DoesNotReportDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: false);
            if (!result.IsOk)
            {
                _ = result.Error;
            }
            """);

        AnalyzerTestHost.AssertNoDiagnostic(diagnostics, DiagnosticIds.UnguardedErrorAccess);
    }

    [Fact]
    public async Task ValueAccess_AfterIsErrEarlyReturn_DoesNotReportDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: true);
            if (result.IsErr)
            {
                return;
            }

            _ = result.Value;
            """);

        AnalyzerTestHost.AssertNoDiagnostic(diagnostics, DiagnosticIds.UnguardedValueAccess);
    }

    [Theory]
    [InlineData("Stop();", false)]
    [InlineData("{ Stop(); }", false)]
    [InlineData("throw new System.Exception();", false)]
    [InlineData("MayReturn();", true)]
    [InlineData("if (abort) Stop();", true)]
    [InlineData("ConditionalStop();", true)]
    [InlineData("UnimplementedStop();", true)]
    [InlineData("UnimplementedStop<int>();", true)]
    [InlineData("result.UnimplementedExtension();", true)]
    [InlineData("ImplementedStop<int>();", false)]
    [InlineData("_ = StopWithCode();", false)]
    [InlineData("_ = abort ? StopWithCode() : 0;", true)]
    [InlineData("{ int _; _ = StopWithCode(); }", true)]
    [InlineData("{ if (abort) goto Read; Stop(); } Read:", true)]
    public async Task ValueAndErrorAccess_AfterGuard_ReportsOnlyIfBranchCanReachAccess(
        string statement, bool expectDiagnostics)
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsForSourceAsync(
            $$"""
            using System.Diagnostics.CodeAnalysis;
            using OpResult;

            static partial class Probe
            {
                [DoesNotReturn]
                static void Stop() => throw new System.Exception();

                [System.Diagnostics.Conditional("OPTIONAL_CHECKS")]
                [DoesNotReturn]
                static void ConditionalStop() => throw new System.Exception();

                [DoesNotReturn]
                static partial void UnimplementedStop();

                [DoesNotReturn]
                static partial void UnimplementedStop<T>();

                [DoesNotReturn]
                static partial void UnimplementedExtension<T>(this OpResult<T> result) where T : notnull;

                [DoesNotReturn]
                static partial void ImplementedStop<T>();
                static partial void ImplementedStop<T>() => throw new System.Exception();

                [DoesNotReturn]
                static int StopWithCode() => throw new System.Exception();

                static void MayReturn() { }

                public static string ReadValue(OpResult<string> result, bool abort)
                {
                    if (result.IsErr) {{statement}}
                    return result.Value;
                }

                public static string ReadError(OpResult<int> result, bool abort)
                {
                    if (result.IsOk) {{statement}}
                    return result.Error.Message;
                }
            }
            """);

        AssertGuardDiagnostics(diagnostics, expectDiagnostics);
    }

    [Theory]
    [InlineData("yield return -1;", true)]
    [InlineData("yield break;", false)]
    public async Task ValueAndErrorAccess_AfterYieldInGuard_ChecksResumption(string statement, bool expectDiagnostics)
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            $$"""
            [System.Diagnostics.CodeAnalysis.DoesNotReturn]
            static void Stop() => throw new System.Exception();

            static System.Collections.Generic.IEnumerable<int> Read(global::OpResult.OpResult<int> result, bool skip)
            {
                if (result.IsErr)
                {
                    if (skip) {{statement}}
                    else Stop();
                }
                yield return result.Value;
                if (result.IsOk)
                {
                    if (skip) {{statement}}
                    else Stop();
                }
                yield return result.Error.Message.Length;
            }
            """);

        AssertGuardDiagnostics(diagnostics, expectDiagnostics);
    }

    [Theory]
    [InlineData("try { result = replacement; throw new System.Exception(); } catch { }", "", true)]
    [InlineData("", "Reset(ref result) + ", true)]
    [InlineData("", "(result = replacement).GetHashCode() + ", true)]
    [InlineData("try { result = replacement; throw new System.Exception(); } finally { }", "", false)]
    [InlineData("", "flag ? Reset(ref result) : ", false, "return 0;")]
    [InlineData("try { if (flag) { result = replacement; throw new System.Exception(); } } catch { return 0; }", "", false, "return 0;")]
    [InlineData("try { result = replacement; throw new System.Exception(); } catch { if (flag) return 0; }", "", true, "return 0;")]
    public async Task ValueAndErrorAccess_AfterGuardAndPossibleWrite_ChecksReachingWrites(
        string statement, string prefix, bool expectDiagnostics, string exit = "Stop();")
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsForSourceAsync(
            $$"""
            using OpResult;
            static class Probe
            {
                [System.Diagnostics.CodeAnalysis.DoesNotReturn]
                static void Stop() => throw new System.Exception();

                static int Reset(ref OpResult<int> result)
                {
                    result = result.IsOk ? default : OpResults.Ok(1);
                    return 0;
                }

                static int ReadValue(OpResult<int> result, OpResult<int> replacement, bool flag)
                {
                    if (result.IsErr) {{exit}}
                    {{statement}}
                    return {{prefix}}result.Value;
                }

                static int ReadError(OpResult<int> result, OpResult<int> replacement, bool flag)
                {
                    if (result.IsOk) {{exit}}
                    {{statement}}
                    return {{prefix}}result.Error.Message.Length;
                }
            }
            """);

        AssertGuardDiagnostics(diagnostics, expectDiagnostics);
    }

    [Theory]
    [InlineData("Stop();")]
    [InlineData("return;")]
    public async Task ValueAndErrorAccess_AfterGuardBeforeSameStatementWrite_DoesNotReportDiagnostics(string exit)
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            $$"""
            [System.Diagnostics.CodeAnalysis.DoesNotReturn]
            static void Stop() => throw new System.Exception();

            static void Replace(ref global::OpResult.OpResult<int> target, string message) => target = default;

            var result = LoadNumber(found: true);
            if (result.IsErr) {{exit}}
            result = OpResults.Ok(result.Value + 1);
            if (result.IsOk) {{exit}}
            Replace(ref result, result.Error.Message);
            """);

        Assert.Empty(diagnostics);
    }

    [Fact]
    public async Task ValueAndErrorAccess_AfterWriteInPreviousIteration_ReportsDiagnostics()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            static int Reset(ref global::OpResult.OpResult<int> target)
            {
                target = target.IsOk ? default : OpResults.Ok(1);
                return 0;
            }

            var result = LoadNumber(found: true);
            if (result.IsOk)
            {
                for (var i = 0; i < 2; i++)
                    _ = i == 0 ? Reset(ref result) : result.Value;
            }
            if (result.IsErr)
            {
                for (var i = 0; i < 2; i++)
                    _ = i == 0 ? Reset(ref result) : result.Error.Message.Length;
            }
            """);

        AssertGuardDiagnostics(diagnostics, expectDiagnostics: true);
    }

    [Theory]
    [InlineData("new Sink(ref result, result.Value)", false)]
    [InlineData("new Sink(ref result, 0) { Number = result.Value }", true)]
    public async Task ValueAndErrorAccess_AfterGuardWithConstructorWrite_ChecksArgumentOrder(
        string creation, bool expectDiagnostics)
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsForSourceAsync(
            $$"""
            using OpResult;
            class Sink
            {
                public int Number { get; set; }
                public Sink(ref OpResult<int> result, int number) => result = result.IsOk ? default : OpResults.Ok(1);

                static void ReadValue(OpResult<int> result)
                {
                    if (result.IsErr) return;
                    _ = {{creation}};
                }

                static void ReadError(OpResult<int> result)
                {
                    if (result.IsOk) return;
                    _ = {{creation.Replace("result.Value", "result.Error.Message.Length")}};
                }
            }
            """);

        AssertGuardDiagnostics(diagnostics, expectDiagnostics);
    }

    [Fact]
    public async Task ValueAccess_AfterReassignmentAndCaughtDoesNotReturnCall_ReportsDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            [System.Diagnostics.CodeAnalysis.DoesNotReturn]
            static void Stop() => throw new System.Exception();

            var result = LoadUser(found: true);
            if (result.IsOk)
            {
                try
                {
                    result = LoadUser(found: false);
                    Stop();
                }
                catch (System.Exception) { }

                _ = result.Value;
            }
            """);

        AnalyzerTestHost.AssertDiagnostic(diagnostics, DiagnosticIds.UnguardedValueAccess);
    }

    [Fact]
    public async Task ValueAccess_AfterIsErrEarlyReturnAndHarmlessStatement_DoesNotReportDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: true);
            if (result.IsErr)
            {
                return;
            }

            var id = 1;
            _ = result.Value;
            """);

        AnalyzerTestHost.AssertNoDiagnostic(diagnostics, DiagnosticIds.UnguardedValueAccess);
    }

    [Fact]
    public async Task ValueAccess_AfterIsErrEarlyReturnWithElseWrite_ReportsDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: true);
            if (result.IsErr)
            {
                return;
            }
            else
            {
                result = LoadUser(found: false);
            }

            _ = result.Value;
            """);

        AnalyzerTestHost.AssertDiagnostic(diagnostics, DiagnosticIds.UnguardedValueAccess);
    }

    [Fact]
    public async Task ErrorAccess_AfterIsOkEarlyReturn_DoesNotReportDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: false);
            if (result.IsOk)
            {
                return;
            }

            _ = result.Error;
            """);

        AnalyzerTestHost.AssertNoDiagnostic(diagnostics, DiagnosticIds.UnguardedErrorAccess);
    }

    [Fact]
    public async Task ErrorAccess_AfterIsOkEarlyReturnWithElseWrite_ReportsDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: false);
            if (result.IsOk)
            {
                return;
            }
            else
            {
                result = LoadUser(found: true);
            }

            _ = result.Error;
            """);

        AnalyzerTestHost.AssertDiagnostic(diagnostics, DiagnosticIds.UnguardedErrorAccess);
    }

    [Fact]
    public async Task ValueAndErrorAccess_InSplitBranches_DoesNotReportDiagnostics()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: true);
            if (result.IsOk)
            {
                _ = result.Value;
            }
            else
            {
                _ = result.Error;
            }
            """);

        AnalyzerTestHost.AssertNoDiagnostic(diagnostics, DiagnosticIds.UnguardedValueAccess);
        AnalyzerTestHost.AssertNoDiagnostic(diagnostics, DiagnosticIds.UnguardedErrorAccess);
    }

    [Fact]
    public async Task ValueAccess_AfterReturnInMutatingGuardBranch_DoesNotReportDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var abort = false;
            var result = LoadUser(found: true);
            if (result.IsOk)
            {
                if (abort)
                {
                    result = LoadUser(found: false);
                    return;
                }

                _ = result.Value;
            }
            """);

        AnalyzerTestHost.AssertNoDiagnostic(diagnostics, DiagnosticIds.UnguardedValueAccess);
    }

    [Fact]
    public async Task ValueAccess_AfterIsErrContinueGuardInLoop_DoesNotReportDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: true);
            for (var i = 0; i < 1; i++)
            {
                if (result.IsErr)
                {
                    continue;
                }

                _ = result.Value;
            }
            """);

        AnalyzerTestHost.AssertNoDiagnostic(diagnostics, DiagnosticIds.UnguardedValueAccess);
    }

    [Fact]
    public async Task ValueAccess_AfterIsErrBreakGuardInLoop_DoesNotReportDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: true);
            for (var i = 0; i < 1; i++)
            {
                if (result.IsErr)
                {
                    break;
                }

                _ = result.Value;
            }
            """);

        AnalyzerTestHost.AssertNoDiagnostic(diagnostics, DiagnosticIds.UnguardedValueAccess);
    }

    [Fact]
    public async Task ValueAccess_AfterNestedLoopMutationAndContinueInsideIsOkBranch_ReportsDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: true);
            if (result.IsOk)
            {
                for (var i = 0; i < 1; i++)
                {
                    result = LoadUser(found: false);
                    continue;
                }

                _ = result.Value;
            }
            """);

        AnalyzerTestHost.AssertDiagnostic(diagnostics, DiagnosticIds.UnguardedValueAccess);
    }

    [Fact]
    public async Task ValueAccess_InsideFieldIsOkBranch_DoesNotReportDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsForSourceAsync(
            """
            #nullable enable

            using global::OpResult;

            public sealed class User
            {
                public User(int id) => Id = id;
                public int Id { get; }
            }

            public sealed class Probe
            {
                private OpResult<User> _cached = OpResults.Ok(new User(1));

                public void Run()
                {
                    if (_cached.IsOk)
                    {
                        _ = _cached.Value;
                    }
                }
            }
            """);

        AnalyzerTestHost.AssertNoDiagnostic(diagnostics, DiagnosticIds.UnguardedValueAccess);
    }

    [Fact]
    public async Task ErrorAccess_InsidePropertyIsErrBranch_DoesNotReportDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsForSourceAsync(
            """
            #nullable enable

            using global::OpResult;

            public sealed class User
            {
                public User(int id) => Id = id;
                public int Id { get; }
            }

            public sealed class Probe
            {
                public OpResult<User> Cached { get; set; } = OpResults.Err("not found");

                public void Run()
                {
                    if (Cached.IsErr)
                    {
                        _ = Cached.Error;
                    }
                }
            }
            """);

        AnalyzerTestHost.AssertNoDiagnostic(diagnostics, DiagnosticIds.UnguardedErrorAccess);
    }

    [Fact]
    public async Task ValueAccess_InsideDifferentInstancePropertyIsOkBranch_ReportsDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsForSourceAsync(
            """
            #nullable enable

            using global::OpResult;

            public sealed class User
            {
                public User(int id) => Id = id;
                public int Id { get; }
            }

            public sealed class Holder
            {
                public OpResult<User> Cached { get; set; } = OpResults.Ok(new User(1));
            }

            public sealed class Probe
            {
                public void Run(Holder first, Holder second)
                {
                    if (first.Cached.IsOk)
                    {
                        _ = second.Cached.Value;
                    }
                }
            }
            """);

        AnalyzerTestHost.AssertDiagnostic(diagnostics, DiagnosticIds.UnguardedValueAccess);
    }

    [Fact]
    public async Task ValueAccess_InsideDifferentIndexerIsOkBranch_ReportsDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsForSourceAsync(
            """
            #nullable enable

            using global::OpResult;

            public sealed class User
            {
                public User(int id) => Id = id;
                public int Id { get; }
            }

            public sealed class ResultBag
            {
                public OpResult<User> this[int index] => index == 0
                    ? OpResults.Ok(new User(1))
                    : OpResults.Err("not found");
            }

            public sealed class Probe
            {
                public void Run(ResultBag results)
                {
                    if (results[0].IsOk)
                    {
                        _ = results[1].Value;
                    }
                }
            }
            """);

        AnalyzerTestHost.AssertDiagnostic(diagnostics, DiagnosticIds.UnguardedValueAccess);
    }

    [Fact]
    public async Task ValueAccess_AfterSiblingMemberWriteInsidePropertyIsOkBranch_DoesNotReportDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsForSourceAsync(
            """
            #nullable enable

            using global::OpResult;

            public sealed class User
            {
                public User(int id) => Id = id;
                public int Id { get; }
            }

            public sealed class Holder
            {
                public OpResult<User> Cached { get; set; } = OpResults.Ok(new User(1));
                public int Other { get; set; }
            }

            public sealed class Probe
            {
                public void Run(Holder holder)
                {
                    if (holder.Cached.IsOk)
                    {
                        holder.Other = 1;
                        _ = holder.Cached.Value;
                    }
                }
            }
            """);

        AnalyzerTestHost.AssertNoDiagnostic(diagnostics, DiagnosticIds.UnguardedValueAccess);
    }

    [Fact]
    public async Task ValueAccess_AfterPayloadMemberWriteInsideIsOkBranch_DoesNotReportDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsForSourceAsync(
            """
            #nullable enable

            using global::OpResult;

            public sealed class User
            {
                public string Name { get; set; } = "";
            }

            public static class Probe
            {
                public static OpResult<User> LoadUser() => OpResults.Ok(new User());

                public static void Run(string name)
                {
                    var result = LoadUser();
                    if (result.IsOk)
                    {
                        result.Value.Name = name;
                        _ = result.Value;
                    }
                }
            }
            """);

        AnalyzerTestHost.AssertNoDiagnostic(diagnostics, DiagnosticIds.UnguardedValueAccess);
    }

    [Fact]
    public async Task OnOk_DoesNotProveSubsequentValueAccess()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: true);
            result.OnOk(user => _ = user.Id);
            _ = result.Value;
            """);

        AnalyzerTestHost.AssertDiagnostic(diagnostics, DiagnosticIds.UnguardedValueAccess);
    }

    [Fact]
    public async Task UnguardedValueAccess_WithNullableDisabled_StillReportsDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: false);
            _ = result.Value;
            """,
            nullableEnabled: false);

        AnalyzerTestHost.AssertDiagnostic(diagnostics, DiagnosticIds.UnguardedValueAccess);
    }

    [Fact]
    public async Task NameofValueAndError_DoesNotReportUnguardedAccessDiagnostics()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: false);
            _ = nameof(result.Value);
            _ = nameof(result.Error);
            """);

        AnalyzerTestHost.AssertNoDiagnostic(diagnostics, DiagnosticIds.UnguardedValueAccess);
        AnalyzerTestHost.AssertNoDiagnostic(diagnostics, DiagnosticIds.UnguardedErrorAccess);
    }

    [Fact]
    public async Task ValueNotNullCheck_ReportsPseudoBranchDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: false);
            if (result.Value != null)
            {
            }
            """);

        AnalyzerTestHost.AssertDiagnostic(diagnostics, DiagnosticIds.PseudoBranchTest);
    }

    [Fact]
    public async Task ValueNullCheck_ReportsPseudoBranchDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: false);
            if (result.Value == null)
            {
            }
            """);

        AnalyzerTestHost.AssertDiagnostic(diagnostics, DiagnosticIds.PseudoBranchTest);
    }

    [Fact]
    public async Task ErrorNotNullCheck_ReportsPseudoBranchDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: false);
            if (result.Error != null)
            {
            }
            """);

        AnalyzerTestHost.AssertDiagnostic(diagnostics, DiagnosticIds.PseudoBranchTest);
    }

    [Fact]
    public async Task ErrorNullCheck_ReportsPseudoBranchDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: false);
            if (result.Error == null)
            {
            }
            """);

        AnalyzerTestHost.AssertDiagnostic(diagnostics, DiagnosticIds.PseudoBranchTest);
    }

    [Fact]
    public async Task ParenthesizedValueNullCheck_ReportsPseudoBranchDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: false);
            if ((result.Value) != null)
            {
            }
            """);

        AnalyzerTestHost.AssertDiagnostic(diagnostics, DiagnosticIds.PseudoBranchTest);
    }

    [Fact]
    public async Task ParenthesizedErrorNullCheck_ReportsPseudoBranchDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: false);
            if ((result.Error) == null)
            {
            }
            """);

        AnalyzerTestHost.AssertDiagnostic(diagnostics, DiagnosticIds.PseudoBranchTest);
    }

    [Fact]
    public async Task ErrorMessageEmptyLiteralCheck_ReportsPseudoBranchDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: false);
            if (result.Error.Message == "")
            {
            }
            """);

        AnalyzerTestHost.AssertDiagnostic(diagnostics, DiagnosticIds.PseudoBranchTest);
    }

    [Fact]
    public async Task ErrorMessageEmptyLiteralCheck_InsideIsErrBranch_DoesNotReportPseudoBranchDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: false);
            if (result.IsErr)
            {
                if (result.Error.Message == "")
                {
                }
            }
            """);

        AnalyzerTestHost.AssertNoDiagnostic(diagnostics, DiagnosticIds.PseudoBranchTest);
    }

    [Fact]
    public async Task ErrorMessageStringEmptyCheck_ReportsPseudoBranchDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: false);
            if (result.Error.Message == string.Empty)
            {
            }
            """);

        AnalyzerTestHost.AssertDiagnostic(diagnostics, DiagnosticIds.PseudoBranchTest);
    }

    [Fact]
    public async Task ErrorMessageNonEmptyChecks_ReportPseudoBranchDiagnostics()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: false);
            if (result.Error.Message != "")
            {
            }

            if (result.Error.Message != string.Empty)
            {
            }
            """);

        Assert.Equal(2, diagnostics.Count(diagnostic => diagnostic.Id == DiagnosticIds.PseudoBranchTest));
    }

    [Fact]
    public async Task ErrorMessageNonEmptyCheck_InsideIsErrBranch_DoesNotReportPseudoBranchDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: false);
            if (result.IsErr)
            {
                if (result.Error.Message != "")
                {
                }
            }
            """);

        AnalyzerTestHost.AssertNoDiagnostic(diagnostics, DiagnosticIds.PseudoBranchTest);
    }

    [Fact]
    public async Task ParenthesizedErrorMessageEmptyCheck_ReportsPseudoBranchDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: false);
            if (((result.Error.Message)) == "")
            {
            }
            """);

        AnalyzerTestHost.AssertDiagnostic(diagnostics, DiagnosticIds.PseudoBranchTest);
    }

    [Fact]
    public async Task PatternNullChecks_ReportPseudoBranchDiagnostics()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: false);
            if (result.Value is not null)
            {
            }

            if (result.Error is null)
            {
            }
            """);

        Assert.Equal(2, diagnostics.Count(diagnostic => diagnostic.Id == DiagnosticIds.PseudoBranchTest));
    }

    [Fact]
    public async Task QualifiedStringEmptyChecks_ReportPseudoBranchDiagnostics()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsForSourceAsync(
            """
            #nullable enable

            using System;
            using global::OpResult;

            public sealed class User
            {
                public User(int id) => Id = id;
                public int Id { get; }
            }

            public static class Probe
            {
                public static OpResult<User> LoadUser(bool found) => found
                    ? OpResults.Ok(new User(1))
                    : OpResults.Err("not found");

                public static void Run()
                {
                    var result = LoadUser(found: false);
                    if (result.Error.Message == String.Empty)
                    {
                    }

                    if (result.Error.Message == System.String.Empty)
                    {
                    }
                }
            }
            """);

        Assert.Equal(2, diagnostics.Count(diagnostic => diagnostic.Id == DiagnosticIds.PseudoBranchTest));
    }

    [Fact]
    public async Task ReversedNullChecks_ReportPseudoBranchDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: false);
            if (null != result.Value)
            {
            }

            if (null == result.Error)
            {
            }
            """);

        Assert.Equal(2, diagnostics.Count(diagnostic => diagnostic.Id == DiagnosticIds.PseudoBranchTest));
    }

    [Fact]
    public async Task ReversedErrorMessageEmptyChecks_ReportPseudoBranchDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: false);
            if ("" == result.Error.Message)
            {
            }

            if (string.Empty == result.Error.Message)
            {
            }
            """);

        Assert.Equal(2, diagnostics.Count(diagnostic => diagnostic.Id == DiagnosticIds.PseudoBranchTest));
    }

    [Fact]
    public async Task ErrorMessageIsNullOrEmptyOnLocalInsideGuard_DoesNotReportPseudoBranchDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: false);
            if (result.IsErr)
            {
                var message = result.Error.Message;
                _ = string.IsNullOrEmpty(message);
            }
            """);

        AnalyzerTestHost.AssertNoDiagnostic(diagnostics, DiagnosticIds.PseudoBranchTest);
    }

    [Fact]
    public async Task ErrorMessageLengthZeroInsideGuard_DoesNotReportPseudoBranchDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: false);
            if (result.IsErr)
            {
                _ = result.Error.Message.Length == 0;
            }
            """);

        AnalyzerTestHost.AssertNoDiagnostic(diagnostics, DiagnosticIds.PseudoBranchTest);
    }

    [Fact]
    public async Task BareOpResultCall_ReportsUnusedResultDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            SaveUser(new User(1));
            """);

        AnalyzerTestHost.AssertDiagnostic(diagnostics, DiagnosticIds.UnusedResultReturnValue);
    }

    [Fact]
    public async Task BareOpResultFluentCall_ReportsUnusedResultDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            LoadUser(found: true).OnOk(user => _ = user.Id);
            """);

        AnalyzerTestHost.AssertDiagnostic(diagnostics, DiagnosticIds.UnusedResultReturnValue);
    }

    [Fact]
    public async Task AssignedOpResultThenDiscarded_DoesNotReportUnusedResultDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = SaveUser(new User(1));
            _ = result;
            """);

        AnalyzerTestHost.AssertNoDiagnostic(diagnostics, DiagnosticIds.UnusedResultReturnValue);
    }

    [Fact]
    public async Task DiscardAssignedOpResultCall_DoesNotReportUnusedResultDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            _ = SaveUser(new User(1));
            """);

        AnalyzerTestHost.AssertNoDiagnostic(diagnostics, DiagnosticIds.UnusedResultReturnValue);
    }

    [Fact]
    public async Task OpResultCallUsedInCondition_DoesNotReportUnusedResultDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            if (SaveUser(new User(1)).IsErr)
            {
                return;
            }
            """);

        AnalyzerTestHost.AssertNoDiagnostic(diagnostics, DiagnosticIds.UnusedResultReturnValue);
    }

    [Fact]
    public async Task ReturnedOpResultCall_DoesNotReportUnusedResultDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            global::OpResult.OpResult Execute()
            {
                return SaveUser(new User(1));
            }

            _ = Execute();
            """);

        AnalyzerTestHost.AssertNoDiagnostic(diagnostics, DiagnosticIds.UnusedResultReturnValue);
    }

    [Fact]
    public async Task VoidMatchCall_DoesNotReportUnusedResultDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            SaveUser(new User(1)).Match(onOk: () => { }, onErr: error => _ = error.Message);
            """);

        AnalyzerTestHost.AssertNoDiagnostic(diagnostics, DiagnosticIds.UnusedResultReturnValue);
    }

    [Fact]
    public async Task DirectErrorMessageRebuild_ReportsChainLossDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: false);
            if (result.IsErr)
            {
                _ = OpResults.Err(result.Error.Message);
            }
            """);

        AnalyzerTestHost.AssertDiagnostic(diagnostics, DiagnosticIds.DirectErrorChainLoss);
    }

    [Fact]
    public async Task GenericDirectErrorMessageRebuild_ReportsChainLossDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: false);
            if (result.IsErr)
            {
                OpResult<User> wrapped = OpResults.Err(result.Error.Message);
                _ = wrapped;
            }
            """);

        AnalyzerTestHost.AssertDiagnostic(diagnostics, DiagnosticIds.DirectErrorChainLoss);
    }

    [Fact]
    public async Task ErrorToErrInsideErrBranch_DoesNotReportChainLossDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: false);
            if (result.IsErr)
            {
                _ = result.Error.ToErr("Could not load profile.");
            }
            """);

        AnalyzerTestHost.AssertNoDiagnostic(diagnostics, DiagnosticIds.DirectErrorChainLoss);
    }

    [Fact]
    public async Task OpResultsErrWithInnerError_DoesNotReportChainLossDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: false);
            if (result.IsErr)
            {
                _ = OpResults.Err("Could not load profile.", result.Error);
            }
            """);

        AnalyzerTestHost.AssertNoDiagnostic(diagnostics, DiagnosticIds.DirectErrorChainLoss);
    }

    [Fact]
    public async Task DirectErrorMessageRebuildWithNullInner_ReportsChainLossDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: false);
            if (result.IsErr)
            {
                _ = OpResults.Err(result.Error.Message, null);
            }
            """);

        AnalyzerTestHost.AssertDiagnostic(diagnostics, DiagnosticIds.DirectErrorChainLoss);
    }

    [Fact]
    public async Task DirectErrorMessageRebuildWithReorderedNamedNullInner_ReportsChainLossDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: false);
            if (result.IsErr)
            {
                _ = OpResults.Err(innerError: null, message: result.Error.Message);
            }
            """);

        AnalyzerTestHost.AssertDiagnostic(diagnostics, DiagnosticIds.DirectErrorChainLoss);
    }

    [Fact]
    public async Task LocalErrorMessageRebuild_DoesNotReportChainLossDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: false);
            if (result.IsErr)
            {
                var message = result.Error.Message;
                _ = OpResults.Err(message);
            }
            """);

        AnalyzerTestHost.AssertNoDiagnostic(diagnostics, DiagnosticIds.DirectErrorChainLoss);
    }

    [Fact]
    public async Task InterpolatedErrorMessageRebuild_DoesNotReportChainLossDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: false);
            if (result.IsErr)
            {
                _ = OpResults.Err($"Failed: {result.Error.Message}");
            }
            """);

        AnalyzerTestHost.AssertNoDiagnostic(diagnostics, DiagnosticIds.DirectErrorChainLoss);
    }

    [Fact]
    public async Task DirectErrorMessageRebuildWithoutErrProof_DoesNotReportChainLossDiagnostic()
    {
        var diagnostics = await AnalyzerTestHost.GetDiagnosticsAsync(
            """
            var result = LoadUser(found: false);
            _ = OpResults.Err(result.Error.Message);
            """);

        AnalyzerTestHost.AssertNoDiagnostic(diagnostics, DiagnosticIds.DirectErrorChainLoss);
    }

    private static void AssertGuardDiagnostics(ImmutableArray<Diagnostic> diagnostics, bool expectDiagnostics)
    {
        if (expectDiagnostics)
        {
            AnalyzerTestHost.AssertDiagnostic(diagnostics, DiagnosticIds.UnguardedValueAccess);
            AnalyzerTestHost.AssertDiagnostic(diagnostics, DiagnosticIds.UnguardedErrorAccess);
        }
        else
        {
            Assert.Empty(diagnostics);
        }
    }
}
