public static class StoryRules
{
    public const int FullHearts = 3;
    public const int ExcellentScore = 350;

    public const int MemoryFullHearts = 5;
    public const int TypingFullHearts = 5;

    public static Grade GradeForHearts(int hearts, int episode = 0)
    {
        int aThreshold = episode == 2 || episode == 3 ? 4 : FullHearts;
        return hearts >= aThreshold ? Grade.A : hearts > 0 ? Grade.B : Grade.F;
    }

    public static int PointsForHearts(int hearts, int episode = 0)
    {
        if (hearts <= 0) return 20;
        if (hearts == 1) return 50;
        return GradeForHearts(hearts, episode) == Grade.A ? 100 : 80;
    }

    public static bool ShouldShowLine(DialogueLine line, int[] choices, Grade[] grades, bool[] hasGrade)
    {
        if (line == null) return false;
        if (line.choiceEpisode >= 0 && (choices == null || line.choiceEpisode >= choices.Length ||
            choices[line.choiceEpisode] != line.choiceIndex)) return false;
        if (line.gradeEpisode >= 0)
        {
            int index = line.gradeEpisode;
            if (grades == null || hasGrade == null || index >= grades.Length || index >= hasGrade.Length || !hasGrade[index]) return false;
            if (line.gradeState == 1 && grades[index] == Grade.F) return false;
            if (line.gradeState == 2 && grades[index] != Grade.F) return false;
        }
        return true;
    }

    public static int FinalEnding(int totalScore, int professorAffinity)
    {
        if (totalScore <= 210) return 2;
        if (totalScore >= ExcellentScore && professorAffinity >= 2) return 3;
        return 1;
    }
}
