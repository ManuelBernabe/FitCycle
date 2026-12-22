using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using FitCycle.Core.Models;
using FitCycle.Infrastructure.Data;
using FitCycle.Infrastructure.Entities;
using Microsoft.EntityFrameworkCore;

namespace FitCycle.Infrastructure.Repositories;

public class SqliteRoutineRepository : IRoutineRepository
{
    private readonly FitCycleDbContext _db;

    public SqliteRoutineRepository(FitCycleDbContext db)
    {
        _db = db;
    }

    public IReadOnlyList<MuscleGroup> GetAllMuscleGroups()
    {
        return _db.MuscleGroups.OrderBy(mg => mg.Id).ToList();
    }

    public IReadOnlyList<Exercise> GetExercises(int? muscleGroupId = null)
    {
        IQueryable<Exercise> query = _db.Exercises;
        if (muscleGroupId.HasValue)
            query = query.Where(e => e.MuscleGroupId == muscleGroupId.Value);
        return query.OrderBy(e => e.Id).ToList();
    }

    // Known exercise images from wger.de
    internal static readonly Dictionary<string, string> KnownExerciseImages = new(StringComparer.OrdinalIgnoreCase)
    {
        // Pecho
        ["Press banca"] = "https://wger.de/media/exercise-images/192/Bench-press-1.png",
        ["Press inclinado"] = "https://wger.de/media/exercise-images/41/Incline-bench-press-1.png",
        ["Press declinado"] = "https://wger.de/media/exercise-images/97/Decline-bench-press-1.png",
        ["Aperturas con mancuernas"] = "https://wger.de/media/exercise-images/238/2fc242d3-5bdd-4f97-99bd-678adb8c96fc.png",
        ["Aperturas en polea"] = "https://wger.de/media/exercise-images/122/Cable-crossover-1.png",
        ["Fondos"] = "https://wger.de/media/exercise-images/83/Bench-dips-1.png",
        ["Pullover"] = "https://wger.de/media/exercise-images/570/dumbbell-pullover-1.png",
        ["Press con mancuernas"] = "https://wger.de/media/exercise-images/97/Decline-bench-press-1.png",
        ["Cruces en polea alta"] = "https://wger.de/media/exercise-images/122/Cable-crossover-1.png",
        ["Cruces en polea baja"] = "https://wger.de/media/exercise-images/122/Cable-crossover-1.png",
        ["Flexiones"] = "https://wger.de/media/exercise-images/120/Push-ups-1.png",
        ["Flexiones diamante"] = "https://wger.de/media/exercise-images/120/Push-ups-1.png",
        ["Press en máquina"] = "https://wger.de/media/exercise-images/192/Bench-press-1.png",
        ["Peck deck"] = "https://wger.de/media/exercise-images/238/2fc242d3-5bdd-4f97-99bd-678adb8c96fc.png",
        // Espalda
        ["Dominadas"] = "https://wger.de/media/exercise-images/475/b0554016-16fd-4dbe-be47-a2a17d16ae0e.jpg",
        ["Remo con barra"] = "https://wger.de/media/exercise-images/109/Barbell-rear-delt-row-1.png",
        ["Jalón al pecho"] = "https://wger.de/media/exercise-images/158/02e8a7c3-dc67-434e-a4bc-77fdecf84b49.webp",
        ["Remo con mancuerna"] = "https://wger.de/media/exercise-images/81/a751a438-ae2d-4751-8d61-cef0e9292174.png",
        ["Remo en polea baja"] = "https://wger.de/media/exercise-images/109/Barbell-rear-delt-row-1.png",
        ["Jalón tras nuca"] = "https://wger.de/media/exercise-images/158/02e8a7c3-dc67-434e-a4bc-77fdecf84b49.webp",
        ["Peso muerto"] = "https://wger.de/media/exercise-images/105/Deadlift-1.png",
        ["Pullover en polea"] = "https://wger.de/media/exercise-images/570/dumbbell-pullover-1.png",
        ["Remo en máquina"] = "https://wger.de/media/exercise-images/109/Barbell-rear-delt-row-1.png",
        ["Dominadas supinas"] = "https://wger.de/media/exercise-images/475/b0554016-16fd-4dbe-be47-a2a17d16ae0e.jpg",
        ["Remo T"] = "https://wger.de/media/exercise-images/109/Barbell-rear-delt-row-1.png",
        ["Face pull"] = "https://wger.de/media/exercise-images/829/ad724e5c-b1ed-49e8-9279-a17545b0dd0b.png",
        ["Hiperextensiones"] = "https://wger.de/media/exercise-images/125/Leg-raises-2.png",
        ["Encogimientos con barra"] = "https://wger.de/media/exercise-images/109/Barbell-rear-delt-row-1.png",
        // Hombros
        ["Press militar"] = "https://wger.de/media/exercise-images/418/fa2a2207-43cb-4dc0-bc2a-039e32544790.png",
        ["Elevaciones laterales"] = "https://wger.de/media/exercise-images/148/lateral-dumbbell-raises-large-2.png",
        ["Elevaciones frontales"] = "https://wger.de/media/exercise-images/256/b7def5bc-2352-499b-b9e5-fff741003831.png",
        ["Pájaros"] = "https://wger.de/media/exercise-images/829/ad724e5c-b1ed-49e8-9279-a17545b0dd0b.png",
        ["Press Arnold"] = "https://wger.de/media/exercise-images/418/fa2a2207-43cb-4dc0-bc2a-039e32544790.png",
        ["Remo al mentón"] = "https://wger.de/media/exercise-images/109/Barbell-rear-delt-row-1.png",
        ["Elevaciones laterales en polea"] = "https://wger.de/media/exercise-images/148/lateral-dumbbell-raises-large-2.png",
        ["Shrugs"] = "https://wger.de/media/exercise-images/109/Barbell-rear-delt-row-1.png",
        ["Rotación externa"] = "https://wger.de/media/exercise-images/829/ad724e5c-b1ed-49e8-9279-a17545b0dd0b.png",
        ["Plancha lateral"] = "https://wger.de/media/exercise-images/458/b7bd9c28-9f1d-4647-bd17-ab6a3adf5770.png",
        // Bíceps
        ["Curl con barra"] = "https://wger.de/media/exercise-images/74/Bicep-curls-1.png",
        ["Curl con mancuernas"] = "https://wger.de/media/exercise-images/81/Biceps-curl-1.png",
        ["Curl martillo"] = "https://wger.de/media/exercise-images/86/Bicep-hammer-curl-1.png",
        ["Curl concentrado"] = "https://wger.de/media/exercise-images/1649/441cc0e5-eca2-4828-8b0a-a0e554abb2ff.jpg",
        ["Curl en predicador"] = "https://wger.de/media/exercise-images/74/Bicep-curls-1.png",
        ["Curl en polea"] = "https://wger.de/media/exercise-images/74/Bicep-curls-1.png",
        ["Curl 21s"] = "https://wger.de/media/exercise-images/74/Bicep-curls-1.png",
        ["Curl araña"] = "https://wger.de/media/exercise-images/74/Bicep-curls-1.png",
        ["Curl con barra Z"] = "https://wger.de/media/exercise-images/74/Bicep-curls-1.png",
        ["Curl inclinado"] = "https://wger.de/media/exercise-images/81/Biceps-curl-1.png",
        ["Curl en máquina"] = "https://wger.de/media/exercise-images/74/Bicep-curls-1.png",
        ["Curl inverso"] = "https://wger.de/media/exercise-images/74/Bicep-curls-1.png",
        // Tríceps
        ["Fondos en paralelas"] = "https://wger.de/media/exercise-images/194/34600351-8b0b-4cb0-8daa-583537be15b0.png",
        ["Extensión con polea"] = "https://wger.de/media/exercise-images/1185/c5ca283d-8958-4fd8-9d59-a3f52a3ac66b.jpg",
        ["Press francés"] = "https://wger.de/media/exercise-images/84/Lying-close-grip-triceps-press-to-chin-1.png",
        ["Patada de tríceps"] = "https://wger.de/media/exercise-images/1185/c5ca283d-8958-4fd8-9d59-a3f52a3ac66b.jpg",
        ["Press cerrado"] = "https://wger.de/media/exercise-images/192/Bench-press-1.png",
        ["Extensión sobre cabeza"] = "https://wger.de/media/exercise-images/1185/c5ca283d-8958-4fd8-9d59-a3f52a3ac66b.jpg",
        ["Dips en banco"] = "https://wger.de/media/exercise-images/83/Bench-dips-1.png",
        ["Extensión con mancuerna"] = "https://wger.de/media/exercise-images/1185/c5ca283d-8958-4fd8-9d59-a3f52a3ac66b.jpg",
        ["Jalón con cuerda"] = "https://wger.de/media/exercise-images/1185/c5ca283d-8958-4fd8-9d59-a3f52a3ac66b.jpg",
        ["Press de tríceps en máquina"] = "https://wger.de/media/exercise-images/194/34600351-8b0b-4cb0-8daa-583537be15b0.png",
        ["Extensión en polea alta"] = "https://wger.de/media/exercise-images/1185/c5ca283d-8958-4fd8-9d59-a3f52a3ac66b.jpg",
        // Piernas
        ["Sentadilla"] = "https://wger.de/media/exercise-images/1805/f166c599-4c03-42a0-9250-47f82a1f096d.jpg",
        ["Prensa"] = "https://wger.de/media/exercise-images/371/d2136f96-3a43-4d4c-9944-1919c4ca1ce1.webp",
        ["Extensión de cuádriceps"] = "https://wger.de/media/exercise-images/851/4d621b17-f6cb-4107-97c0-9f44e9a2dbc6.webp",
        ["Curl femoral"] = "https://wger.de/media/exercise-images/364/b318dde9-f5f2-489f-940a-cd864affb9e3.png",
        ["Zancadas"] = "https://wger.de/media/exercise-images/984/5c7ffe68-e7b2-47f3-a22a-f9cc28640432.png",
        ["Sentadilla búlgara"] = "https://wger.de/media/exercise-images/984/5c7ffe68-e7b2-47f3-a22a-f9cc28640432.png",
        ["Sentadilla hack"] = "https://wger.de/media/exercise-images/1805/f166c599-4c03-42a0-9250-47f82a1f096d.jpg",
        ["Peso muerto rumano"] = "https://wger.de/media/exercise-images/1750/c5ff74e1-b494-4df0-a13f-89c630b88ef9.webp",
        ["Elevación de gemelos"] = "https://wger.de/media/exercise-images/371/d2136f96-3a43-4d4c-9944-1919c4ca1ce1.webp",
        ["Sentadilla goblet"] = "https://wger.de/media/exercise-images/1805/f166c599-4c03-42a0-9250-47f82a1f096d.jpg",
        ["Prensa de gemelos"] = "https://wger.de/media/exercise-images/371/d2136f96-3a43-4d4c-9944-1919c4ca1ce1.webp",
        ["Step up"] = "https://wger.de/media/exercise-images/984/5c7ffe68-e7b2-47f3-a22a-f9cc28640432.png",
        ["Sentadilla sumo"] = "https://wger.de/media/exercise-images/1805/f166c599-4c03-42a0-9250-47f82a1f096d.jpg",
        ["Abductores"] = "https://wger.de/media/exercise-images/364/b318dde9-f5f2-489f-940a-cd864affb9e3.png",
        ["Aductores"] = "https://wger.de/media/exercise-images/364/b318dde9-f5f2-489f-940a-cd864affb9e3.png",
        ["Leg curl sentado"] = "https://wger.de/media/exercise-images/364/b318dde9-f5f2-489f-940a-cd864affb9e3.png",
        // Abdominales
        ["Crunch"] = "https://wger.de/media/exercise-images/91/Crunches-1.png",
        ["Plancha"] = "https://wger.de/media/exercise-images/458/b7bd9c28-9f1d-4647-bd17-ab6a3adf5770.png",
        ["Elevación de piernas"] = "https://wger.de/media/exercise-images/125/Leg-raises-2.png",
        ["Russian twist"] = "https://wger.de/media/exercise-images/1193/70ca5d80-3847-4a8c-8882-c6e9e485e29e.png",
        ["Crunch en polea"] = "https://wger.de/media/exercise-images/91/Crunches-1.png",
        ["Ab wheel"] = "https://wger.de/media/exercise-images/458/b7bd9c28-9f1d-4647-bd17-ab6a3adf5770.png",
        ["Mountain climbers"] = "https://wger.de/media/exercise-images/458/b7bd9c28-9f1d-4647-bd17-ab6a3adf5770.png",
        ["Crunch bicicleta"] = "https://wger.de/media/exercise-images/91/Crunches-1.png",
        ["V-ups"] = "https://wger.de/media/exercise-images/125/Leg-raises-2.png",
        ["Dead bug"] = "https://wger.de/media/exercise-images/458/b7bd9c28-9f1d-4647-bd17-ab6a3adf5770.png",
        ["Hollow hold"] = "https://wger.de/media/exercise-images/458/b7bd9c28-9f1d-4647-bd17-ab6a3adf5770.png",
        ["Elevación de piernas colgado"] = "https://wger.de/media/exercise-images/125/Leg-raises-2.png",
        ["Woodchop"] = "https://wger.de/media/exercise-images/1193/70ca5d80-3847-4a8c-8882-c6e9e485e29e.png",
        // Glúteos
        ["Hip thrust"] = "https://wger.de/media/exercise-images/1614/7f3cfae2-e062-4211-9a6b-5a10851ce7f4.jpg",
        ["Patada de glúteo"] = "https://wger.de/media/exercise-images/1613/a851fe9d-771f-44da-82f0-799e02ae3fd1.jpg",
        ["Puente de glúteos"] = "https://wger.de/media/exercise-images/1614/7f3cfae2-e062-4211-9a6b-5a10851ce7f4.jpg",
        ["Abducción de cadera"] = "https://wger.de/media/exercise-images/1613/a851fe9d-771f-44da-82f0-799e02ae3fd1.jpg",
        ["Kickback en polea"] = "https://wger.de/media/exercise-images/1613/a851fe9d-771f-44da-82f0-799e02ae3fd1.jpg",
        ["Clamshell"] = "https://wger.de/media/exercise-images/1614/7f3cfae2-e062-4211-9a6b-5a10851ce7f4.jpg",
        ["Peso muerto sumo"] = "https://wger.de/media/exercise-images/105/Deadlift-1.png",
        ["Fire hydrant"] = "https://wger.de/media/exercise-images/1613/a851fe9d-771f-44da-82f0-799e02ae3fd1.jpg",
        // Unaccented aliases (from exercises.js suggestions / PDF import)
        ["Jalon al pecho"] = "https://wger.de/media/exercise-images/158/02e8a7c3-dc67-434e-a4bc-77fdecf84b49.webp",
        ["Jalon tras nuca"] = "https://wger.de/media/exercise-images/158/02e8a7c3-dc67-434e-a4bc-77fdecf84b49.webp",
        ["Extension con polea"] = "https://wger.de/media/exercise-images/1185/c5ca283d-8958-4fd8-9d59-a3f52a3ac66b.jpg",
        ["Extension de cuadriceps"] = "https://wger.de/media/exercise-images/851/4d621b17-f6cb-4107-97c0-9f44e9a2dbc6.webp",
        ["Extension sobre cabeza"] = "https://wger.de/media/exercise-images/1185/c5ca283d-8958-4fd8-9d59-a3f52a3ac66b.jpg",
        ["Extension con mancuerna"] = "https://wger.de/media/exercise-images/1185/c5ca283d-8958-4fd8-9d59-a3f52a3ac66b.jpg",
        ["Extension en polea alta"] = "https://wger.de/media/exercise-images/1185/c5ca283d-8958-4fd8-9d59-a3f52a3ac66b.jpg",
        ["Press frances"] = "https://wger.de/media/exercise-images/84/Lying-close-grip-triceps-press-to-chin-1.png",
        ["Jalon con cuerda"] = "https://wger.de/media/exercise-images/1185/c5ca283d-8958-4fd8-9d59-a3f52a3ac66b.jpg",
        ["Press de triceps en maquina"] = "https://wger.de/media/exercise-images/194/34600351-8b0b-4cb0-8daa-583537be15b0.png",
        ["Patada de triceps"] = "https://wger.de/media/exercise-images/1185/c5ca283d-8958-4fd8-9d59-a3f52a3ac66b.jpg",
        ["Pajaros"] = "https://wger.de/media/exercise-images/829/ad724e5c-b1ed-49e8-9279-a17545b0dd0b.png",
        ["Remo al menton"] = "https://wger.de/media/exercise-images/109/Barbell-rear-delt-row-1.png",
        ["Rotacion externa"] = "https://wger.de/media/exercise-images/829/ad724e5c-b1ed-49e8-9279-a17545b0dd0b.png",
        ["Elevacion de piernas"] = "https://wger.de/media/exercise-images/125/Leg-raises-2.png",
        ["Elevacion de piernas colgado"] = "https://wger.de/media/exercise-images/125/Leg-raises-2.png",
        ["Elevacion de gemelos"] = "https://wger.de/media/exercise-images/371/d2136f96-3a43-4d4c-9944-1919c4ca1ce1.webp",
        ["Sentadilla bulgara"] = "https://wger.de/media/exercise-images/984/5c7ffe68-e7b2-47f3-a22a-f9cc28640432.png",
        ["Curl arana"] = "https://wger.de/media/exercise-images/74/Bicep-curls-1.png",
        ["Curl en maquina"] = "https://wger.de/media/exercise-images/74/Bicep-curls-1.png",
        ["Press en maquina"] = "https://wger.de/media/exercise-images/192/Bench-press-1.png",
        ["Remo en maquina"] = "https://wger.de/media/exercise-images/109/Barbell-rear-delt-row-1.png",
        ["Patada de gluteo"] = "https://wger.de/media/exercise-images/1613/a851fe9d-771f-44da-82f0-799e02ae3fd1.jpg",
        ["Puente de gluteos"] = "https://wger.de/media/exercise-images/1614/7f3cfae2-e062-4211-9a6b-5a10851ce7f4.jpg",
        ["Abduccion de cadera"] = "https://wger.de/media/exercise-images/1613/a851fe9d-771f-44da-82f0-799e02ae3fd1.jpg",
        ["Biceps"] = "https://wger.de/media/exercise-images/74/Bicep-curls-1.png",
        ["Triceps"] = "https://wger.de/media/exercise-images/1185/c5ca283d-8958-4fd8-9d59-a3f52a3ac66b.jpg",
    };

    // Common aliases — maps alternate PDF names to canonical dictionary keys
    private static readonly Dictionary<string, string> ExerciseAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        // Pecho
        ["Press de banca"] = "Press banca",
        ["Press de banca plano"] = "Press banca",
        ["Press plano"] = "Press banca",
        ["Press plano con barra"] = "Press banca",
        ["Press plano con mancuernas"] = "Press con mancuernas",
        ["Press banca plano"] = "Press banca",
        ["Press banca inclinado"] = "Press inclinado",
        ["Press inclinado con mancuernas"] = "Press inclinado",
        ["Press inclinado con barra"] = "Press inclinado",
        ["Press declinado con barra"] = "Press declinado",
        ["Press declinado con mancuernas"] = "Press declinado",
        ["Aperturas"] = "Aperturas con mancuernas",
        ["Aperturas planas"] = "Aperturas con mancuernas",
        ["Aperturas inclinadas"] = "Aperturas con mancuernas",
        ["Cruces en polea"] = "Cruces en polea alta",
        ["Crossover"] = "Cruces en polea alta",
        ["Cable crossover"] = "Cruces en polea alta",
        ["Flexiones de pecho"] = "Flexiones",
        ["Push ups"] = "Flexiones",
        ["Push-ups"] = "Flexiones",
        // Espalda
        ["Dominadas pronas"] = "Dominadas",
        ["Pull ups"] = "Dominadas",
        ["Pull-ups"] = "Dominadas",
        ["Chin ups"] = "Dominadas supinas",
        ["Chin-ups"] = "Dominadas supinas",
        ["Remo con barra t"] = "Remo T",
        ["Remo en barra t"] = "Remo T",
        ["Jalón frontal"] = "Jalón al pecho",
        ["Jalón al pecho agarre cerrado"] = "Jalón al pecho",
        ["Jalón al pecho agarre ancho"] = "Jalón al pecho",
        ["Jalón al pecho con agarre neutro"] = "Jalón al pecho",
        ["Remo con mancuernas"] = "Remo con mancuerna",
        ["Remo unilateral"] = "Remo con mancuerna",
        ["Remo en polea"] = "Remo en polea baja",
        ["Remo sentado en polea"] = "Remo en polea baja",
        ["Remo gironda"] = "Remo en polea baja",
        ["Face pulls"] = "Face pull",
        ["Peso muerto convencional"] = "Peso muerto",
        ["Encogimientos"] = "Encogimientos con barra",
        ["Shrugs con barra"] = "Shrugs",
        ["Shrugs con mancuernas"] = "Shrugs",
        ["Hiperextensión"] = "Hiperextensiones",
        // Hombros
        ["Press militar con barra"] = "Press militar",
        ["Press militar con mancuernas"] = "Press militar",
        ["Press de hombro"] = "Press militar",
        ["Press de hombros"] = "Press militar",
        ["Elevación lateral"] = "Elevaciones laterales",
        ["Elevación frontal"] = "Elevaciones frontales",
        ["Elevaciones laterales con mancuernas"] = "Elevaciones laterales",
        ["Pájaros con mancuernas"] = "Pájaros",
        ["Pájaro"] = "Pájaros",
        ["Remo al mentón con barra"] = "Remo al mentón",
        ["Rotaciones externas"] = "Rotación externa",
        // Bíceps
        ["Curl de bíceps"] = "Curl con barra",
        ["Curl de bíceps con barra"] = "Curl con barra",
        ["Curl de bíceps con mancuernas"] = "Curl con mancuernas",
        ["Curl alterno"] = "Curl con mancuernas",
        ["Curl alterno con mancuernas"] = "Curl con mancuernas",
        ["Curl tipo martillo"] = "Curl martillo",
        ["Curl en banco predicador"] = "Curl en predicador",
        ["Curl predicador"] = "Curl en predicador",
        ["Curl scott"] = "Curl en predicador",
        ["Curl con barra ez"] = "Curl con barra Z",
        ["Curl con barra recta"] = "Curl con barra",
        ["Curl concentración"] = "Curl concentrado",
        // Tríceps
        ["Extensión de tríceps"] = "Extensión con polea",
        ["Extensión de tríceps en polea"] = "Extensión con polea",
        ["Extensiones de tríceps"] = "Extensión con polea",
        ["Jalón de tríceps"] = "Jalón con cuerda",
        ["Jalón de tríceps con cuerda"] = "Jalón con cuerda",
        ["Press francés con barra"] = "Press francés",
        ["Press francés con mancuernas"] = "Press francés",
        ["Fondos en banco"] = "Dips en banco",
        ["Dips"] = "Fondos en paralelas",
        ["Press cerrado con barra"] = "Press cerrado",
        ["Extensión sobre la cabeza"] = "Extensión sobre cabeza",
        ["Extensión de tríceps sobre cabeza"] = "Extensión sobre cabeza",
        ["Patada trasera"] = "Patada de tríceps",
        ["Kickback"] = "Patada de tríceps",
        ["Kickback de tríceps"] = "Patada de tríceps",
        // Piernas
        ["Sentadillas"] = "Sentadilla",
        ["Sentadilla con barra"] = "Sentadilla",
        ["Sentadilla libre"] = "Sentadilla",
        ["Sentadilla profunda"] = "Sentadilla",
        ["Prensa de piernas"] = "Prensa",
        ["Prensa inclinada"] = "Prensa",
        ["Leg press"] = "Prensa",
        ["Extensiones de cuádriceps"] = "Extensión de cuádriceps",
        ["Extensión de pierna"] = "Extensión de cuádriceps",
        ["Leg extension"] = "Extensión de cuádriceps",
        ["Curl femoral tumbado"] = "Curl femoral",
        ["Curl femoral sentado"] = "Leg curl sentado",
        ["Leg curl"] = "Curl femoral",
        ["Zancada"] = "Zancadas",
        ["Lunges"] = "Zancadas",
        ["Sentadilla búlgara con mancuernas"] = "Sentadilla búlgara",
        ["Bulgarian split squat"] = "Sentadilla búlgara",
        ["Peso muerto rumano con barra"] = "Peso muerto rumano",
        ["Peso muerto rumano con mancuernas"] = "Peso muerto rumano",
        ["Rdl"] = "Peso muerto rumano",
        ["Elevación de talones"] = "Elevación de gemelos",
        ["Elevaciones de gemelos"] = "Elevación de gemelos",
        ["Calf raise"] = "Elevación de gemelos",
        ["Sentadilla en hack"] = "Sentadilla hack",
        ["Sentadilla en multipower"] = "Sentadilla",
        ["Sentadilla en smith"] = "Sentadilla",
        ["Máquina de abductores"] = "Abductores",
        ["Máquina de aductores"] = "Aductores",
        // Abdominales
        ["Crunches"] = "Crunch",
        ["Crunch abdominal"] = "Crunch",
        ["Plancha frontal"] = "Plancha",
        ["Plank"] = "Plancha",
        ["Elevación de piernas tumbado"] = "Elevación de piernas",
        ["Elevaciones de piernas"] = "Elevación de piernas",
        ["Leg raises"] = "Elevación de piernas",
        ["Rueda abdominal"] = "Ab wheel",
        // Glúteos
        ["Hip thrust con barra"] = "Hip thrust",
        ["Patada de glúteo en polea"] = "Patada de glúteo",
        ["Puente glúteo"] = "Puente de glúteos",
        ["Puente de glúteo"] = "Puente de glúteos",
        ["Glute bridge"] = "Puente de glúteos",
    };

    /// <summary>
    /// Find the best matching image URL for an exercise name.
    /// Tries: exact match → alias → normalized fuzzy match.
    /// </summary>
    internal static string? FindImageUrl(string name)
    {
        // 1. Exact match (case-insensitive)
        if (KnownExerciseImages.TryGetValue(name, out var url))
            return url;

        // 2. Alias match
        if (ExerciseAliases.TryGetValue(name, out var canonical) &&
            KnownExerciseImages.TryGetValue(canonical, out url))
            return url;

        // 3. Normalized match — remove articles/prepositions, accents, lowercase
        var normalized = NormalizeName(name);
        foreach (var kvp in KnownExerciseImages)
        {
            if (NormalizeName(kvp.Key) == normalized)
                return kvp.Value;
        }

        // 4. Try alias normalization
        foreach (var kvp in ExerciseAliases)
        {
            if (NormalizeName(kvp.Key) == normalized &&
                KnownExerciseImages.TryGetValue(kvp.Value, out url))
                return url;
        }

        // 5. Partial: if name contains a known exercise name (e.g. "Press banca con mancuernas" contains "Press banca")
        foreach (var kvp in KnownExerciseImages)
        {
            if (normalized.Contains(NormalizeName(kvp.Key)) && NormalizeName(kvp.Key).Length >= 6)
                return kvp.Value;
        }

        return null;
    }

    private static string NormalizeName(string name)
    {
        // Lowercase
        var s = name.ToLowerInvariant();
        // Remove accents
        s = RemoveAccents(s);
        // Remove common Spanish articles/prepositions
        s = Regex.Replace(s, @"\b(de|del|con|en|el|la|los|las|al|un|una|tipo)\b", " ");
        // Collapse whitespace
        s = Regex.Replace(s, @"\s+", " ").Trim();
        return s;
    }

    private static string RemoveAccents(string text)
    {
        var normalized = text.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(normalized.Length);
        foreach (var c in normalized)
        {
            if (UnicodeCategory.NonSpacingMark != CharUnicodeInfo.GetUnicodeCategory(c))
                sb.Append(c);
        }
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    public void UpdatePlaceholderImages()
    {
        var exercises = _db.Exercises
            .Where(e => e.ImageUrl.Contains("placehold"))
            .ToList();

        foreach (var ex in exercises)
        {
            var realUrl = FindImageUrl(ex.Name);
            if (realUrl != null)
            {
                ex.ImageUrl = realUrl;
            }
        }

        if (exercises.Count > 0)
            _db.SaveChanges();
    }

    public Exercise AddExercise(string name, int muscleGroupId)
    {
        if (!_db.MuscleGroups.Any(mg => mg.Id == muscleGroupId))
            throw new ArgumentException("Grupo muscular no válido.");

        var imageUrl = FindImageUrl(name)
            ?? $"https://placehold.co/400x300/EEE/31343C.png?font=montserrat&text={Uri.EscapeDataString(name)}";

        var exercise = new Exercise
        {
            Name = name,
            MuscleGroupId = muscleGroupId,
            ImageUrl = imageUrl
        };
        _db.Exercises.Add(exercise);
        _db.SaveChanges();
        return exercise;
    }

    public Exercise? RenameExercise(int exerciseId, string newName)
    {
        if (string.IsNullOrWhiteSpace(newName)) return null;
        var exercise = _db.Exercises.FirstOrDefault(e => e.Id == exerciseId);
        if (exercise == null) return null;
        exercise.Name = newName.Trim();
        _db.SaveChanges();
        return exercise;
    }

    public Exercise? SetExerciseImageUrl(int exerciseId, string imageUrl)
    {
        var exercise = _db.Exercises.FirstOrDefault(e => e.Id == exerciseId);
        if (exercise == null) return null;
        exercise.ImageUrl = imageUrl ?? string.Empty;
        _db.SaveChanges();
        return exercise;
    }

    public Exercise? SetExerciseVideoUrl(int exerciseId, string videoUrl)
    {
        var exercise = _db.Exercises.FirstOrDefault(e => e.Id == exerciseId);
        if (exercise == null) return null;
        exercise.VideoUrl = string.IsNullOrWhiteSpace(videoUrl) ? null : videoUrl.Trim();
        _db.SaveChanges();
        return exercise;
    }

    public WeekRoutine GetWeekRoutine(int userId)
    {
        var validDays = new[]
        {
            DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday,
            DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday
        };

        var days = validDays.Select(d => BuildDayRoutine(d, userId)).OrderBy(d => d.Day).ToList();
        return new WeekRoutine { Days = days };
    }

    public DayRoutine GetDayRoutine(DayOfWeek day, int userId) => BuildDayRoutine(day, userId);

    public DayRoutine SetDayRoutine(DayOfWeek day, List<int> muscleGroupIds, List<RoutineExerciseInput> exercises, int userId,
        string cardioType = "", int cardioMinutes = 0, string absExercise = "", int absSets = 0, int absReps = 0)
    {
        // All 7 days supported

        // Remove existing assignments
        var existingMg = _db.DayMuscleGroups.Where(d => d.Day == day && d.UserId == userId);
        _db.DayMuscleGroups.RemoveRange(existingMg);

        var existingEx = _db.DayExercises.Where(d => d.Day == day && d.UserId == userId);
        _db.DayExercises.RemoveRange(existingEx);

        // Add muscle groups
        var validMgIds = muscleGroupIds
            .Where(id => _db.MuscleGroups.Any(mg => mg.Id == id))
            .Distinct()
            .ToList();

        foreach (var mgId in validMgIds)
        {
            _db.DayMuscleGroups.Add(new DayMuscleGroupEntity { Day = day, MuscleGroupId = mgId, UserId = userId });
        }

        // Add exercises — preserve incoming order via Position.
        // SetDetails (JSON array) is the source of truth. If it's valid and non-empty, derive
        // Sets/Reps/Weight from it so the two fields can never drift apart. If it's empty or
        // malformed, fall back to the legacy Sets/Reps/Weight scalars and synthesize an array
        // so future reads from the frontend always have a usable setDetails payload.
        for (int i = 0; i < exercises.Count; i++)
        {
            var input = exercises[i];
            if (!_db.Exercises.Any(e => e.Id == input.ExerciseId)) continue;

            var (normalizedJson, setsCount, mainReps, mainWeight) =
                NormalizeSetDetails(input.SetDetails, input.Sets, input.Reps, input.Weight);

            // Biweekly variant: only persist ids that exist and differ from the main one.
            int? alternateId = input.AlternateExerciseId;
            if (alternateId.HasValue
                && (alternateId.Value == input.ExerciseId || !_db.Exercises.Any(e => e.Id == alternateId.Value)))
            {
                alternateId = null;
            }

            _db.DayExercises.Add(new DayExerciseEntity
            {
                Day = day,
                ExerciseId = input.ExerciseId,
                Sets = setsCount,
                Reps = mainReps,
                Weight = mainWeight,
                SetDetails = normalizedJson,
                SupersetGroup = input.SupersetGroup,
                Notes = input.Notes ?? string.Empty,
                Position = i,
                UserId = userId,
                AlternateExerciseId = alternateId,
                // Per-exercise rest: 10 s – 15 min, anything else means "use the general rest".
                RestSeconds = input.RestSeconds is >= 10 and <= 900 ? input.RestSeconds : null,
                // Rep range: the top must be above the planned reps (else it is just fixed reps).
                RepsMax = input.RepsMax is int top && top > mainReps && top <= 100 ? top : null
            });
        }

        // Upsert day extras (cardio/abs)
        var existingExtras = _db.DayExtras.FirstOrDefault(d => d.Day == day && d.UserId == userId);
        if (!string.IsNullOrEmpty(cardioType) || cardioMinutes > 0 || !string.IsNullOrEmpty(absExercise) || absSets > 0 || absReps > 0)
        {
            if (existingExtras != null)
            {
                existingExtras.CardioType = cardioType ?? string.Empty;
                existingExtras.CardioMinutes = cardioMinutes;
                existingExtras.AbsExercise = absExercise ?? string.Empty;
                existingExtras.AbsSets = absSets;
                existingExtras.AbsReps = absReps;
            }
            else
            {
                _db.DayExtras.Add(new DayExtrasEntity
                {
                    Day = day,
                    UserId = userId,
                    CardioType = cardioType ?? string.Empty,
                    CardioMinutes = cardioMinutes,
                    AbsExercise = absExercise ?? string.Empty,
                    AbsSets = absSets,
                    AbsReps = absReps
                });
            }
        }
        else if (existingExtras != null)
        {
            _db.DayExtras.Remove(existingExtras);
        }

        _db.SaveChanges();
        return BuildDayRoutine(day, userId);
    }

    private DayRoutine BuildDayRoutine(DayOfWeek day, int userId)
    {
        var muscleGroupIds = _db.DayMuscleGroups
            .Where(d => d.Day == day && d.UserId == userId)
            .Select(d => d.MuscleGroupId)
            .ToList();

        var muscleGroups = _db.MuscleGroups
            .Where(mg => muscleGroupIds.Contains(mg.Id))
            .ToList();

        var dayExercises = _db.DayExercises
            .Where(d => d.Day == day && d.UserId == userId)
            .Include(d => d.Exercise)
            .OrderBy(d => d.Position).ThenBy(d => d.Id)
            .ToList();

        var isAltWeek = FitCycle.Core.BiweeklyRotation.IsAlternateWeek(DateTime.UtcNow);

        var routineExercises = dayExercises.Select(de =>
        {
            // Biweekly variant: on "B" weeks the alternate exercise IS this week's exercise.
            // Serving the swap from the repository means the workout page, the prefill and
            // the saved logs all use the correct variant (and its own weight history) with
            // no client-side week logic.
            Exercise? served = de.Exercise;
            Exercise? other = null;
            if (de.AlternateExerciseId.HasValue)
            {
                var alt = _db.Exercises.FirstOrDefault(e => e.Id == de.AlternateExerciseId.Value);
                if (alt != null)
                {
                    if (isAltWeek) { other = served; served = alt; }
                    else { other = alt; }
                }
            }

            var mg = served != null
                ? _db.MuscleGroups.FirstOrDefault(m => m.Id == served.MuscleGroupId)
                : null;

            return new RoutineExercise
            {
                ExerciseId = served?.Id ?? de.ExerciseId,
                ExerciseName = served?.Name ?? string.Empty,
                Sets = de.Sets,
                Reps = de.Reps,
                Weight = de.Weight,
                SetDetails = de.SetDetails ?? string.Empty,
                SupersetGroup = de.SupersetGroup,
                Notes = de.Notes ?? string.Empty,
                ImageUrl = served?.ImageUrl ?? string.Empty,
                MuscleGroupName = mg?.Name ?? string.Empty,
                BaseExerciseId = de.ExerciseId,
                AlternateExerciseId = de.AlternateExerciseId,
                RestSeconds = de.RestSeconds,
                RepsMax = de.RepsMax,
                AlternateExerciseName = other?.Name ?? string.Empty,
                IsAlternateWeek = de.AlternateExerciseId.HasValue && isAltWeek
            };
        }).ToList();

        var extras = _db.DayExtras.FirstOrDefault(d => d.Day == day && d.UserId == userId);

        return new DayRoutine
        {
            Day = day,
            MuscleGroups = muscleGroups,
            Exercises = routineExercises,
            CardioType = extras?.CardioType ?? string.Empty,
            CardioMinutes = extras?.CardioMinutes ?? 0,
            AbsExercise = extras?.AbsExercise ?? string.Empty,
            AbsSets = extras?.AbsSets ?? 0,
            AbsReps = extras?.AbsReps ?? 0
        };
    }

    /// <summary>
    /// Reconciles the JSON setDetails payload from the client with the legacy scalar fields.
    /// The JSON array, when present and well-formed, is the source of truth — Sets/Reps/Weight
    /// are derived from it. When the JSON is missing or invalid, we synthesize one from the
    /// scalars so reads always have a usable setDetails payload.
    /// Returns (normalizedJsonString, setsCount, mainReps, mainWeight).
    /// </summary>
    internal static (string json, int sets, int reps, decimal weight) NormalizeSetDetails(
        string? setDetailsJson, int legacySets, int legacyReps, decimal legacyWeight)
    {
        List<SetEntry>? parsed = null;
        if (!string.IsNullOrWhiteSpace(setDetailsJson))
        {
            try
            {
                parsed = JsonSerializer.Deserialize<List<SetEntry>>(
                    setDetailsJson!,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            }
            catch (JsonException) { parsed = null; }
        }

        if (parsed == null || parsed.Count == 0)
        {
            // Synthesize from scalars. Clamp sets to a sane range so callers can't blow up
            // the array length.
            var count = Math.Clamp(legacySets <= 0 ? 3 : legacySets, 1, 30);
            var reps = legacyReps <= 0 ? 12 : legacyReps;
            var defaults = new List<SetEntry>();
            for (int i = 0; i < count; i++)
                defaults.Add(new SetEntry { reps = reps, weight = legacyWeight, tempoPos = 0, tempoNeg = 0, grip = "" });
            return (JsonSerializer.Serialize(defaults), count, reps, legacyWeight);
        }

        // Clean each entry — guard against negatives / NaN-ish junk from old payloads.
        foreach (var s in parsed)
        {
            if (s.reps <= 0) s.reps = 12;
            if (s.weight < 0) s.weight = 0;
            if (s.tempoPos < 0) s.tempoPos = 0;
            if (s.tempoNeg < 0) s.tempoNeg = 0;
            s.grip ??= "";
            // Timed set (plank, farmer walk…): hold time in seconds, 5 s – 30 min. Anything
            // else means a normal reps set and the field is dropped from the JSON.
            s.secs = s.secs is int secs && secs >= 5 ? Math.Min(secs, 1800) : null;
        }

        var mainReps = parsed[0].reps;
        var mainWeight = parsed.Max(s => s.weight);
        var normalized = JsonSerializer.Serialize(parsed);
        return (normalized, parsed.Count, mainReps, mainWeight);
    }

    // Small DTO mirroring the JSON shape used by the frontend setDetails array.
    internal class SetEntry
    {
        public int reps { get; set; }
        public decimal weight { get; set; }
        public int tempoPos { get; set; }
        public int tempoNeg { get; set; }
        public string? grip { get; set; }
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public int? secs { get; set; }
    }
}
