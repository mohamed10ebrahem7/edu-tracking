using EduTracking.Domain.Common;

namespace EduTracking.Domain.Courses;

/// <summary>Value object: a final score from 0 to 100 and its letter grade.</summary>
public sealed record Grade
{
    public const decimal PassingScore = 60m;

    public decimal Score { get; }

    private Grade(decimal score) => Score = score;

    public static Grade Create(decimal score)
    {
        if (score is < 0 or > 100)
            throw new DomainException("Score must be between 0 and 100.");

        return new Grade(decimal.Round(score, 2));
    }

    public string Letter => Score switch
    {
        >= 90 => "A",
        >= 80 => "B",
        >= 70 => "C",
        >= PassingScore => "D",
        _ => "F",
    };

    public bool IsPassing => Score >= PassingScore;

    public override string ToString() => $"{Score} ({Letter})";
}
