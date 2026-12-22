using FitCycle.Core.Models;

namespace FitCycle.Infrastructure.Repositories;

public interface IRoutineRepository
{
    IReadOnlyList<MuscleGroup> GetAllMuscleGroups();
    IReadOnlyList<Exercise> GetExercises(int? muscleGroupId = null);
    Exercise AddExercise(string name, int muscleGroupId);
    Exercise? RenameExercise(int exerciseId, string newName);
    Exercise? SetExerciseImageUrl(int exerciseId, string imageUrl);
    Exercise? SetExerciseVideoUrl(int exerciseId, string videoUrl);
    WeekRoutine GetWeekRoutine(int userId);
    DayRoutine GetDayRoutine(DayOfWeek day, int userId);
    DayRoutine SetDayRoutine(DayOfWeek day, List<int> muscleGroupIds, List<RoutineExerciseInput> exercises, int userId,
        string cardioType = "", int cardioMinutes = 0, string absExercise = "", int absSets = 0, int absReps = 0);
}

public record RoutineExerciseInput(int ExerciseId, int Sets, int Reps, decimal Weight, string SetDetails = "", int SupersetGroup = 0, string Notes = "", int? AlternateExerciseId = null, int? RestSeconds = null, int? RepsMax = null);
