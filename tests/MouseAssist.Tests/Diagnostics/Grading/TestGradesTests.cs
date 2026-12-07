using MouseAssist.Diagnostics.Grading;
using MouseAssist.Diagnostics.Reporting;
using static MouseAssist.Tests.Diagnostics.RowFactory;

namespace MouseAssist.Tests.Diagnostics.Grading;

public sealed class TestGradesTests
{
    [Theory]
    [InlineData(1.0, 1.0)]
    [InlineData(0.95, 1.5)]
    [InlineData(0.9, 2.0)]
    [InlineData(0.5, 6.0)]
    [InlineData(0.0, 6.0)]
    public void Success_rate_maps_to_school_grade(double rate, double grade) =>
        Assert.Equal(grade, TestGrades.FromSuccessRate(rate), 6);

    [Fact]
    public void Sub_tasks_count_equally_so_a_weak_one_stays_visible()
    {
        var rows = Many(20, TaskKeys.SingleClick, "Success")
            .Concat(Many(19, TaskKeys.DoubleClick, "Success")).Concat(Many(1, TaskKeys.DoubleClick, "TooSlowForDoubleClick"))
            .Concat(Many(10, TaskKeys.SeparateClicks, "MergedIntoDoubleClick"))
            .ToArray();

        var grade = TestGrades.Grade(TestGrades.Clicks, rows)!;

        Assert.Equal(3, grade.Parts.Count);
        Assert.Equal((1.0 + 1.5 + 6.0) / 3, grade.Value, 1);
        Assert.Equal("befriedigend", grade.Word);
    }

    [Fact]
    public void Aim_grade_combines_hits_and_clean_first_movements()
    {
        var clean = Many(5, TaskKeys.Aim, "Hit", (MetricKeys.PrimaryEndAlongPx, 0), (MetricKeys.Overshoot, 0), (MetricKeys.Undershoot, 0), (MetricKeys.LateralMiss, 0));
        var over = Many(5, TaskKeys.Aim, "Hit", (MetricKeys.PrimaryEndAlongPx, 30), (MetricKeys.Overshoot, 1), (MetricKeys.Undershoot, 0), (MetricKeys.LateralMiss, 0));

        var grade = TestGrades.Grade(TestGrades.Aim, clean.Concat(over).ToArray())!;

        Assert.Equal(["Trefferquote", "Saubere erste Bewegung"], grade.Parts.Select(p => p.Label));
        Assert.Equal(2.3, grade.Value, 6); // (1,0 + 3,5) / 2 = 2,25, kaufmännisch gerundet
    }

    [Fact]
    public void No_valid_trials_give_no_grade_and_overall_ignores_missing()
    {
        Assert.Null(TestGrades.Grade(TestGrades.Drag, []));
        Assert.Equal(2.5, TestGrades.Overall([new TestGrade(2, []), null, new TestGrade(3, [])]));
        Assert.Null(TestGrades.Overall([null]));
    }
}
