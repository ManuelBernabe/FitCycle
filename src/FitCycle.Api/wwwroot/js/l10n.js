// FitCycle Localization — ported from FitCycle.App/Services/L10n.cs

let _lang = 'es';

const Strings = {
  // === Days ===
  Monday:    { es: 'Lunes',     en: 'Monday',    fr: 'Lundi' },
  Tuesday:   { es: 'Martes',    en: 'Tuesday',   fr: 'Mardi' },
  Wednesday: { es: 'Miércoles', en: 'Wednesday', fr: 'Mercredi' },
  Thursday:  { es: 'Jueves',    en: 'Thursday',  fr: 'Jeudi' },
  Friday:    { es: 'Viernes',   en: 'Friday',    fr: 'Vendredi' },
  Saturday:  { es: 'Sábado',    en: 'Saturday',  fr: 'Samedi' },
  Sunday:    { es: 'Domingo',   en: 'Sunday',    fr: 'Dimanche' },

  // === Muscle Groups (key = MG_{spanish name}) ===
  MG_Pecho:        { en: 'Chest',     fr: 'Poitrine' },
  MG_Espalda:      { en: 'Back',      fr: 'Dos' },
  MG_Hombros:      { en: 'Shoulders', fr: 'Épaules' },
  'MG_Bíceps':     { en: 'Biceps',    fr: 'Biceps' },
  'MG_Tríceps':    { en: 'Triceps',   fr: 'Triceps' },
  MG_Piernas:      { en: 'Legs',      fr: 'Jambes' },
  MG_Abdominales:  { en: 'Abs',       fr: 'Abdominaux' },
  'MG_Glúteos':    { en: 'Glutes',    fr: 'Fessiers' },

  // === Exercise Names (key = EX_{spanish name}) ===
  // Pecho
  'EX_Press banca':              { en: 'Bench press',           fr: 'Developpe couche' },
  'EX_Press inclinado':          { en: 'Incline bench press',   fr: 'Developpe incline' },
  'EX_Press declinado':          { en: 'Decline bench press',   fr: 'Developpe decline' },
  'EX_Aperturas con mancuernas': { en: 'Dumbbell flyes',        fr: 'Ecartes halteres' },
  'EX_Aperturas en polea':       { en: 'Cable flyes',           fr: 'Ecartes poulie' },
  'EX_Fondos':                   { en: 'Dips',                  fr: 'Dips' },
  'EX_Pullover':                 { en: 'Pullover',              fr: 'Pullover' },
  'EX_Press con mancuernas':     { en: 'Dumbbell press',        fr: 'Developpe halteres' },
  'EX_Cruces en polea alta':     { en: 'High cable crossover',  fr: 'Croise poulie haute' },
  'EX_Cruces en polea baja':     { en: 'Low cable crossover',   fr: 'Croise poulie basse' },
  'EX_Flexiones':                { en: 'Push-ups',              fr: 'Pompes' },
  'EX_Flexiones diamante':       { en: 'Diamond push-ups',      fr: 'Pompes diamant' },
  'EX_Press en maquina':         { en: 'Machine press',         fr: 'Presse pectorale' },
  'EX_Peck deck':                { en: 'Pec deck',              fr: 'Pec deck' },
  // Espalda
  'EX_Dominadas':                { en: 'Pull-ups',              fr: 'Tractions' },
  'EX_Remo con barra':           { en: 'Barbell row',           fr: 'Rowing barre' },
  'EX_Jalon al pecho':           { en: 'Lat pulldown',          fr: 'Tirage poitrine' },
  'EX_Remo con mancuerna':       { en: 'Dumbbell row',          fr: 'Rowing haltere' },
  'EX_Remo en polea baja':       { en: 'Seated cable row',      fr: 'Rowing poulie basse' },
  'EX_Jalon tras nuca':          { en: 'Behind neck pulldown',  fr: 'Tirage nuque' },
  'EX_Peso muerto':              { en: 'Deadlift',              fr: 'Souleve de terre' },
  'EX_Pullover en polea':        { en: 'Cable pullover',        fr: 'Pullover poulie' },
  'EX_Remo en maquina':          { en: 'Machine row',           fr: 'Rowing machine' },
  'EX_Dominadas supinas':        { en: 'Chin-ups',              fr: 'Tractions supination' },
  'EX_Remo T':                   { en: 'T-bar row',             fr: 'Rowing en T' },
  'EX_Face pull':                { en: 'Face pull',             fr: 'Face pull' },
  'EX_Hiperextensiones':         { en: 'Hyperextensions',       fr: 'Hyperextensions' },
  'EX_Encogimientos con barra':  { en: 'Barbell shrugs',        fr: 'Haussements barre' },
  // Hombros
  'EX_Press militar':            { en: 'Military press',        fr: 'Developpe militaire' },
  'EX_Elevaciones laterales':    { en: 'Lateral raises',        fr: 'Elevations laterales' },
  'EX_Elevaciones frontales':    { en: 'Front raises',          fr: 'Elevations frontales' },
  'EX_Pajaros':                  { en: 'Reverse flyes',         fr: 'Oiseau' },
  'EX_Press Arnold':             { en: 'Arnold press',          fr: 'Developpe Arnold' },
  'EX_Remo al menton':           { en: 'Upright row',           fr: 'Rowing menton' },
  'EX_Elevaciones laterales en polea': { en: 'Cable lateral raises', fr: 'Elevations laterales poulie' },
  'EX_Shrugs':                   { en: 'Shrugs',                fr: 'Shrugs' },
  'EX_Rotacion externa':         { en: 'External rotation',     fr: 'Rotation externe' },
  'EX_Plancha lateral':          { en: 'Side plank',            fr: 'Planche laterale' },
  // Bíceps
  'EX_Curl con barra':           { en: 'Barbell curl',          fr: 'Curl barre' },
  'EX_Curl con mancuernas':      { en: 'Dumbbell curl',         fr: 'Curl halteres' },
  'EX_Curl martillo':            { en: 'Hammer curl',           fr: 'Curl marteau' },
  'EX_Curl concentrado':         { en: 'Concentration curl',    fr: 'Curl concentre' },
  'EX_Curl en predicador':       { en: 'Preacher curl',         fr: 'Curl pupitre' },
  'EX_Curl en polea':            { en: 'Cable curl',            fr: 'Curl poulie' },
  'EX_Curl 21s':                 { en: '21s curl',              fr: 'Curl 21s' },
  'EX_Curl arana':               { en: 'Spider curl',           fr: 'Curl araignee' },
  'EX_Curl con barra Z':         { en: 'EZ bar curl',           fr: 'Curl barre EZ' },
  'EX_Curl inclinado':           { en: 'Incline curl',          fr: 'Curl incline' },
  'EX_Curl en maquina':          { en: 'Machine curl',          fr: 'Curl machine' },
  'EX_Curl inverso':             { en: 'Reverse curl',          fr: 'Curl inverse' },
  // Tríceps
  'EX_Fondos en paralelas':      { en: 'Parallel bar dips',     fr: 'Dips paralleles' },
  'EX_Extension con polea':      { en: 'Cable pushdown',        fr: 'Extension poulie' },
  'EX_Press frances':            { en: 'Skull crushers',        fr: 'Barre au front' },
  'EX_Patada de triceps':        { en: 'Tricep kickback',       fr: 'Extension triceps' },
  'EX_Press cerrado':            { en: 'Close grip bench press', fr: 'Developpe serre' },
  'EX_Extension sobre cabeza':   { en: 'Overhead extension',    fr: 'Extension au-dessus tete' },
  'EX_Dips en banco':            { en: 'Bench dips',            fr: 'Dips banc' },
  'EX_Extension con mancuerna':  { en: 'Dumbbell extension',    fr: 'Extension haltere' },
  'EX_Jalon con cuerda':         { en: 'Rope pushdown',         fr: 'Tirage corde' },
  'EX_Press de triceps en maquina': { en: 'Machine tricep press', fr: 'Presse triceps machine' },
  'EX_Extension en polea alta':  { en: 'High cable extension',  fr: 'Extension poulie haute' },
  // Piernas
  'EX_Sentadilla':               { en: 'Squat',                 fr: 'Squat' },
  'EX_Prensa':                   { en: 'Leg press',             fr: 'Presse a cuisses' },
  'EX_Extension de cuadriceps':  { en: 'Leg extension',         fr: 'Extension jambes' },
  'EX_Curl femoral':             { en: 'Leg curl',              fr: 'Curl ischio-jambiers' },
  'EX_Zancadas':                 { en: 'Lunges',                fr: 'Fentes' },
  'EX_Sentadilla bulgara':       { en: 'Bulgarian split squat', fr: 'Squat bulgare' },
  'EX_Sentadilla hack':          { en: 'Hack squat',            fr: 'Hack squat' },
  'EX_Peso muerto rumano':       { en: 'Romanian deadlift',     fr: 'Souleve de terre roumain' },
  'EX_Elevacion de gemelos':     { en: 'Calf raises',           fr: 'Mollets debout' },
  'EX_Sentadilla goblet':        { en: 'Goblet squat',          fr: 'Squat goblet' },
  'EX_Prensa de gemelos':        { en: 'Calf press',            fr: 'Mollets presse' },
  'EX_Step up':                  { en: 'Step up',               fr: 'Step up' },
  'EX_Sentadilla sumo':          { en: 'Sumo squat',            fr: 'Squat sumo' },
  'EX_Abductores':               { en: 'Hip abduction',         fr: 'Abducteurs' },
  'EX_Aductores':                { en: 'Hip adduction',         fr: 'Adducteurs' },
  'EX_Leg curl sentado':         { en: 'Seated leg curl',       fr: 'Leg curl assis' },
  // Abdominales
  'EX_Crunch':                   { en: 'Crunch',                fr: 'Crunch' },
  'EX_Plancha':                  { en: 'Plank',                 fr: 'Planche' },
  'EX_Elevacion de piernas':     { en: 'Leg raises',            fr: 'Releve de jambes' },
  'EX_Russian twist':            { en: 'Russian twist',         fr: 'Russian twist' },
  'EX_Crunch en polea':          { en: 'Cable crunch',          fr: 'Crunch poulie' },
  'EX_Ab wheel':                 { en: 'Ab wheel',              fr: 'Ab wheel' },
  'EX_Mountain climbers':        { en: 'Mountain climbers',     fr: 'Mountain climbers' },
  'EX_Crunch bicicleta':         { en: 'Bicycle crunch',        fr: 'Crunch bicyclette' },
  'EX_V-ups':                    { en: 'V-ups',                 fr: 'V-ups' },
  'EX_Dead bug':                 { en: 'Dead bug',              fr: 'Dead bug' },
  'EX_Hollow hold':              { en: 'Hollow hold',           fr: 'Hollow hold' },
  'EX_Elevacion de piernas colgado': { en: 'Hanging leg raises', fr: 'Releve jambes suspendues' },
  'EX_Woodchop':                 { en: 'Woodchop',              fr: 'Woodchop' },
  // Glúteos
  'EX_Hip thrust':               { en: 'Hip thrust',            fr: 'Hip thrust' },
  'EX_Patada de gluteo':         { en: 'Glute kickback',        fr: 'Kickback fessier' },
  'EX_Puente de gluteos':        { en: 'Glute bridge',          fr: 'Pont fessier' },
  'EX_Abduccion de cadera':      { en: 'Hip abduction',         fr: 'Abduction hanche' },
  'EX_Kickback en polea':        { en: 'Cable kickback',        fr: 'Kickback poulie' },
  'EX_Clamshell':                { en: 'Clamshell',             fr: 'Clamshell' },
  'EX_Peso muerto sumo':         { en: 'Sumo deadlift',         fr: 'Souleve terre sumo' },
  'EX_Fire hydrant':             { en: 'Fire hydrant',          fr: 'Fire hydrant' },

  // === General ===
  Loading:            { es: 'Cargando...',             en: 'Loading...',           fr: 'Chargement...' },
  ServiceUnavailable: { es: 'Servicio no disponible',  en: 'Service unavailable',  fr: 'Service indisponible' },
  ErrorFmt:           { es: 'Error: {0}',              en: 'Error: {0}',           fr: 'Erreur : {0}' },
  Saving:             { es: 'Guardando...',             en: 'Saving...',            fr: 'Enregistrement...' },
  UnknownError:       { es: 'Error desconocido',        en: 'Unknown error',        fr: 'Erreur inconnue' },

  // === Buttons ===
  Save:     { es: 'Guardar',        en: 'Save',     fr: 'Enregistrer' },
  Cancel:   { es: 'Cancelar',       en: 'Cancel',   fr: 'Annuler' },
  Yes:      { es: 'Sí',             en: 'Yes',      fr: 'Oui' },
  No:       { es: 'No',             en: 'No',       fr: 'Non' },
  Confirm:  { es: 'Confirmar',      en: 'Confirm',  fr: 'Confirmer' },
  Next:     { es: 'Siguiente',      en: 'Next',     fr: 'Suivant' },
  Previous: { es: 'Anterior',       en: 'Previous', fr: 'Précédent' },
  Start:    { es: 'Iniciar',        en: 'Start',    fr: 'Démarrer' },
  Pause:    { es: 'Pausar',         en: 'Pause',    fr: 'Pause' },
  Reset:    { es: 'Reiniciar',      en: 'Reset',    fr: 'Réinitialiser' },
  Finish:   { es: 'Finalizar',      en: 'Finish',   fr: 'Terminer' },
  Edit:     { es: 'Editar',         en: 'Edit',     fr: 'Modifier' },
  Delete:   { es: 'Borrar',         en: 'Delete',   fr: 'Supprimer' },
  Create:   { es: 'Crear',          en: 'Create',   fr: 'Créer' },
  Add:      { es: 'Agregar',        en: 'Add',      fr: 'Ajouter' },
  Back:     { es: 'Volver',         en: 'Back',     fr: 'Retour' },
  Logout:   { es: 'Cerrar Sesión',  en: 'Log Out',  fr: 'Déconnexion' },
  LogoutAllDevices: { es: 'Cerrar sesión en todos los dispositivos', en: 'Log out of all devices', fr: 'Se déconnecter de tous les appareils' },
  LogoutAllConfirm: { es: '¿Cerrar la sesión en todos tus dispositivos (este incluido)? Tendrás que volver a entrar en cada uno.', en: 'Log out of all your devices (including this one)? You will need to sign in again on each.', fr: 'Vous déconnecter de tous vos appareils (celui-ci compris) ? Il faudra vous reconnecter sur chacun.' },

  // === Login ===
  AppName:           { es: 'FitCycle',                                 en: 'FitCycle',                              fr: 'FitCycle' },
  SignIn:            { es: 'Iniciar Sesión',                           en: 'Sign In',                               fr: 'Connexion' },
  CreateAccount:     { es: 'Crear Cuenta',                             en: 'Create Account',                        fr: 'Créer un compte' },
  Username:          { es: 'Nombre de usuario',                        en: 'Username',                              fr: "Nom d'utilisateur" },
  Email:             { es: 'Email',                                    en: 'Email',                                 fr: 'E-mail' },
  Password:          { es: 'Contraseña',                               en: 'Password',                              fr: 'Mot de passe' },
  Register:          { es: 'Registrarse',                              en: 'Register',                              fr: "S'inscrire" },
  NoAccountSignUp:   { es: '¿No tienes cuenta? Regístrate',            en: "Don't have an account? Sign up",        fr: 'Pas de compte ? Inscrivez-vous' },
  HaveAccountSignIn: { es: '¿Ya tienes cuenta? Inicia sesión',         en: 'Already have an account? Sign in',      fr: 'Déjà un compte ? Connectez-vous' },

  // === Routines ===
  MyWeeklyRoutine:   { es: 'Mi Rutina Semanal',                        en: 'My Weekly Routine',                     fr: 'Ma Routine Hebdomadaire' },
  ConfigureWeekly:   { es: 'Configura y entrena tu rutina semanal',     en: 'Configure and train your weekly routine', fr: 'Configurez et entraînez votre routine hebdomadaire' },
  NoGroupsAssigned:  { es: 'Sin grupos asignados',                      en: 'No groups assigned',                    fr: 'Aucun groupe assigné' },
  DeleteRoutineMsg:  { es: '¿Eliminar la rutina de este día?',          en: "Delete this day's routine?",            fr: 'Supprimer la routine de ce jour ?' },
  StartWorkout:      { es: 'Empezar',                                   en: 'Start',                                 fr: 'Commencer' },
  TabRoutines:       { es: 'Rutinas',                                   en: 'Routines',                              fr: 'Routines' },
  TabStats:          { es: 'Estadísticas',                              en: 'Statistics',                             fr: 'Statistiques' },

  // === EditDay ===
  EditDay:                { es: 'Editar Día',                                        en: 'Edit Day',                              fr: 'Modifier le jour' },
  SelectGroupsExercises:  { es: 'Selecciona grupos musculares y ejercicios:',         en: 'Select muscle groups and exercises:',   fr: 'Sélectionnez les groupes musculaires et exercices :' },
  Sets:                   { es: 'Series:',                                            en: 'Sets:',                                 fr: 'Séries :' },
  Reps:                   { es: 'Reps:',                                              en: 'Reps:',                                 fr: 'Reps :' },
  AddExercise:            { es: '+ Agregar ejercicio',                                en: '+ Add exercise',                        fr: '+ Ajouter un exercice' },
  DayOrder:               { es: 'Orden del día',                                     en: 'Day order',                             fr: 'Ordre du jour' },
  DayOrderHint:           { es: 'Reordena los ejercicios libremente',                 en: 'Reorder exercises freely',              fr: 'Réorganisez librement les exercices' },
  ChangeImage:            { es: 'Cambiar imagen',                                     en: 'Change image',                          fr: "Changer l'image" },
  UploadingImage:         { es: 'Subiendo imagen...',                                 en: 'Uploading image...',                    fr: "Envoi de l'image..." },
  ImageTooLarge:          { es: 'La imagen excede 5 MB',                              en: 'Image exceeds 5 MB',                    fr: "L'image dépasse 5 Mo" },
  ManualWeight:           { es: 'Peso manual',                                        en: 'Manual weight',                         fr: 'Poids manuel' },
  EnterWeightHint:        { es: 'Escribe el peso usado en esta serie',                en: 'Enter the weight used in this set',     fr: 'Entrez le poids utilisé dans cette série' },
  SwitchPartner:          { es: 'Cambiar a pareja',                                   en: 'Switch partner',                        fr: 'Changer de paire' },
  RestEnded:              { es: '¡Descanso terminado!',                                en: 'Rest ended!',                           fr: 'Repos terminé !' },
  RestOverlayLabel:       { es: 'Descanso',                                            en: 'Rest',                                  fr: 'Repos' },
  RestOverlayHint:        { es: 'La siguiente serie se desbloquea al llegar a 0',      en: 'The next set unlocks when it reaches 0', fr: 'La série suivante se débloque à 0' },
  RestSkipBtn:            { es: '✕ Saltar el descanso',                                en: '✕ Skip the rest',                       fr: '✕ Passer le repos' },
  PrefilledFrom:          { es: 'Pesos del {0} ({1} ejercicios, {2} series)',          en: 'Weights from {0} ({1} exercises, {2} sets)', fr: 'Poids du {0} ({1} exercices, {2} séries)' },
  PrefilledNone:          { es: 'No hay registros anteriores para este día',           en: 'No previous workouts for this day',     fr: 'Pas d’entraînements précédents pour ce jour' },
  RestoreFromLastWorkout: { es: '↺ Restaurar pesos del último entrenamiento',          en: '↺ Restore weights from last workout',    fr: '↺ Restaurer les poids du dernier entraînement' },
  RestoredFromLast:       { es: 'Restaurado del {0}: {1} pesos. Recuerda pulsar Guardar.', en: 'Restored from {0}: {1} weights. Remember to press Save.', fr: 'Restauré du {0} : {1} poids. N’oubliez pas d’enregistrer.' },
  AutoPopulateImagesTitle:   { es: 'Auto-poblar imágenes con IA',                       en: 'Auto-populate images with AI',          fr: 'Remplir images avec IA' },
  AutoPopulateImagesDesc:    { es: 'La IA mapeará cada ejercicio sin imagen real a uno del catálogo wger.de.', en: 'AI will map each exercise without a real image to one in the wger.de catalog.', fr: 'L’IA associera chaque exercice sans image réelle à un du catalogue wger.de.' },
  AutoPopulateImagesBtn:     { es: '🤖 Buscar imágenes con IA',                          en: '🤖 Find images with AI',                fr: '🤖 Chercher images avec IA' },
  AutoPopulateImagesRunning: { es: '🤖 Procesando...',                                   en: '🤖 Processing...',                      fr: '🤖 En cours...' },
  AutoPopulateImagesDone:    { es: '✅ {0} ejercicios actualizados con imágenes',         en: '✅ {0} exercises updated with images',  fr: '✅ {0} exercices mis à jour avec images' },
  AutoPopulateImagesConfirm: { es: '¿Lanzar el proceso de auto-poblar imágenes? Usará tu cuota de IA.', en: 'Run the auto-populate images process? Will use AI quota.', fr: 'Lancer le processus de remplissage automatique d’images ? Utilisera votre quota IA.' },
  CustomName:             { es: 'Escribir nombre personalizado...',                   en: 'Type custom name...',                   fr: 'Saisir un nom personnalisé...' },
  NewExercise:            { es: 'Nuevo ejercicio',                                    en: 'New exercise',                          fr: 'Nouvel exercice' },
  ExerciseNameFor:        { es: 'Nombre del ejercicio para {0}:',                     en: 'Exercise name for {0}:',                fr: "Nom de l'exercice pour {0} :" },
  AddExerciseTo:          { es: 'Agregar ejercicio a {0}',                            en: 'Add exercise to {0}',                   fr: 'Ajouter un exercice à {0}' },
  SelectExercise:         { es: 'Seleccionar ejercicio',                              en: 'Select exercise',                       fr: 'Sélectionner un exercice' },
  ConfirmDeleteExercise:  { es: "¿Eliminar '{0}' de este día?",                       en: "Remove '{0}' from this day?",           fr: "Supprimer '{0}' de ce jour ?" },
  Weight:                 { es: 'Peso',                                              en: 'Weight',                                fr: 'Poids' },
  WeightKg:               { es: 'kg',                                                en: 'kg',                                    fr: 'kg' },
  WeightProgress:         { es: 'Progreso de peso',                                  en: 'Weight Progress',                       fr: 'Progression du poids' },

  // === Workout ===
  Workout:           { es: 'Entrenamiento',                             en: 'Workout',                               fr: 'Entraînement' },
  Rest:              { es: 'DESCANSO',                                  en: 'REST',                                   fr: 'REPOS' },
  Min:               { es: 'Min:',                                      en: 'Min:',                                   fr: 'Min :' },
  Sec:               { es: 'Seg:',                                      en: 'Sec:',                                   fr: 'Sec :' },
  ExerciseProgress:  { es: 'Ejercicio {0} de {1}',                      en: 'Exercise {0} of {1}',                    fr: 'Exercice {0} sur {1}' },
  SetsRepsFormat:    { es: '{0} series x {1} repeticiones',             en: '{0} sets x {1} reps',                    fr: '{0} séries x {1} répétitions' },
  NoExercisesDay:    { es: 'No hay ejercicios configurados para este día.', en: 'No exercises configured for this day.', fr: 'Aucun exercice configuré pour ce jour.' },
  NoImage:           { es: 'Sin imagen',                                en: 'No image',                               fr: "Pas d'image" },
  SetN:              { es: 'Serie {0} de {1}',                          en: 'Set {0} of {1}',                          fr: 'Série {0} sur {1}' },
  AddSet:            { es: 'Añadir serie',                              en: 'Add set',                                 fr: 'Ajouter série' },
  PrevSet:           { es: 'Serie ant.',                                en: 'Prev set',                                fr: 'Série préc.' },
  NextSet:           { es: 'Sig. serie',                                en: 'Next set',                                fr: 'Série suiv.' },
  NextExercise:      { es: 'Sig. ejercicio',                            en: 'Next exercise',                           fr: 'Exercice suiv.' },

  // === Summary ===
  Summary:           { es: 'Resumen',                                   en: 'Summary',                                fr: 'Résumé' },
  WorkoutCompleted:  { es: 'Entrenamiento completado',                  en: 'Workout completed',                      fr: 'Entraînement terminé' },
  Duration:          { es: 'Duración',                                  en: 'Duration',                               fr: 'Durée' },
  Exercises:         { es: 'Ejercicios',                                en: 'Exercises',                               fr: 'Exercices' },
  TotalSets:         { es: 'Series totales',                            en: 'Total sets',                              fr: 'Séries totales' },
  WeeklyWorkouts:    { es: 'Entrenamientos esta semana',                en: 'Workouts this week',                      fr: 'Entraînements cette semaine' },
  ExercisesDone:     { es: 'Ejercicios realizados',                     en: 'Exercises done',                          fr: 'Exercices réalisés' },
  BackToRoutines:    { es: 'Volver a Rutinas',                          en: 'Back to Routines',                        fr: 'Retour aux routines' },

  // === Stats ===
  YourProgress:        { es: 'Tu Progreso',                              en: 'Your Progress',                          fr: 'Votre Progrès' },
  Workouts:            { es: 'Entrenamientos',                            en: 'Workouts',                               fr: 'Entraînements' },
  TotalReps:           { es: 'Reps totales',                              en: 'Total reps',                             fr: 'Reps totales' },
  WeeklyWorkoutsChart: { es: 'Entrenamientos por semana',                 en: 'Workouts per week',                      fr: 'Entraînements par semaine' },
  MostFrequent:        { es: 'Ejercicios más frecuentes',                 en: 'Most frequent exercises',                fr: 'Exercices les plus fréquents' },
  RecentHistory:       { es: 'Historial reciente',                        en: 'Recent history',                         fr: 'Historique récent' },
  NoWorkoutsYet:       { es: 'Aún no hay entrenamientos registrados',     en: 'No workouts recorded yet',               fr: 'Aucun entraînement enregistré' },
  ExercisesCount:      { es: '{0} ejercicios · {1}',                      en: '{0} exercises · {1}',                     fr: '{0} exercices · {1}' },
  MinSuffix:           { es: ' min',                                      en: ' min',                                    fr: ' min' },
  SecSuffix:           { es: 's',                                         en: 's',                                       fr: 's' },

  // === Account ===
  MyAccount:           { es: 'Mi Cuenta',                                 en: 'My Account',                              fr: 'Mon Compte' },
  EditProfile:         { es: 'Editar Perfil',                             en: 'Edit Profile',                            fr: 'Modifier le profil' },
  UserManagement:      { es: 'Gestión de Usuarios',                       en: 'User Management',                         fr: 'Gestion des utilisateurs' },
  CreateUser:          { es: '+ Crear Usuario',                           en: '+ Create User',                           fr: '+ Créer un utilisateur' },
  CreateUserTitle:     { es: 'Crear Usuario',                             en: 'Create User',                             fr: 'Créer un utilisateur' },
  EditUserTitle:       { es: 'Editar Usuario',                            en: 'Edit User',                               fr: "Modifier l'utilisateur" },
  SelectRole:          { es: 'Seleccionar Rol',                           en: 'Select Role',                             fr: 'Sélectionner le rôle' },
  CreatingUser:        { es: 'Creando usuario...',                        en: 'Creating user...',                        fr: "Création de l'utilisateur..." },
  UserCreated:         { es: 'Usuario creado correctamente',              en: 'User created successfully',               fr: 'Utilisateur créé avec succès' },
  ErrorCreatingUser:   { es: 'Error al crear usuario',                    en: 'Error creating user',                     fr: 'Erreur lors de la création' },
  UpdatingUser:        { es: 'Actualizando usuario...',                   en: 'Updating user...',                        fr: "Mise à jour de l'utilisateur..." },
  UserUpdated:         { es: 'Usuario actualizado',                       en: 'User updated',                            fr: 'Utilisateur mis à jour' },
  ErrorUpdatingUser:   { es: 'Error al actualizar usuario',               en: 'Error updating user',                     fr: 'Erreur lors de la mise à jour' },
  ChangePassword:      { es: 'Cambiar Contraseña',                        en: 'Change Password',                         fr: 'Changer le mot de passe' },
  NewPasswordFor:      { es: "Nueva contraseña para '{0}':",              en: "New password for '{0}':",                  fr: "Nouveau mot de passe pour '{0}' :" },
  PasswordMinLength:   { es: 'La contraseña debe tener al menos 6 caracteres', en: 'Password must be at least 6 characters', fr: 'Le mot de passe doit comporter au moins 6 caractères' },
  ChangingPassword:    { es: 'Cambiando contraseña...',                   en: 'Changing password...',                    fr: 'Changement du mot de passe...' },
  PasswordUpdated:     { es: 'Contraseña actualizada',                    en: 'Password updated',                        fr: 'Mot de passe mis à jour' },
  ErrorChangingPassword: { es: 'Error al cambiar contraseña',             en: 'Error changing password',                 fr: 'Erreur lors du changement' },
  ConfirmDeleteUser:   { es: "¿Eliminar al usuario '{0}'?",              en: "Delete user '{0}'?",                       fr: "Supprimer l'utilisateur '{0}' ?" },
  DeletingUser:        { es: 'Eliminando usuario...',                     en: 'Deleting user...',                        fr: 'Suppression...' },
  UserDeleted:         { es: 'Usuario eliminado',                         en: 'User deleted',                            fr: 'Utilisateur supprimé' },
  ErrorDeletingUser:   { es: 'Error al eliminar usuario',                 en: 'Error deleting user',                     fr: 'Erreur lors de la suppression' },
  Updating:            { es: 'Actualizando...',                           en: 'Updating...',                             fr: 'Mise à jour...' },
  ProfileUpdated:      { es: 'Perfil actualizado',                        en: 'Profile updated',                         fr: 'Profil mis à jour' },
  ErrorUpdatingProfile:{ es: 'Error al actualizar perfil',                en: 'Error updating profile',                  fr: 'Erreur lors de la mise à jour' },
  UserInfoError:       { es: 'No se pudo obtener la información del usuario', en: 'Could not get user information',      fr: "Impossible d'obtenir les informations" },
  PasswordKey:         { es: 'Clave',                                     en: 'Key',                                     fr: 'Clé' },
  DeleteUserBtn:       { es: 'Eliminar',                                  en: 'Delete',                                  fr: 'Supprimer' },
  BackToRoutinesBtn:   { es: '← Volver a Rutinas',                       en: '← Back to Routines',                     fr: '← Retour aux routines' },

  // === Superset ===
  Superset:       { es: 'Superserie',                       en: 'Superset',                  fr: 'Superserie' },
  LinkSuperset:   { es: 'Vincular superserie',              en: 'Link superset',             fr: 'Lier superserie' },
  UnlinkSuperset: { es: 'Desvincular',                      en: 'Unlink',                    fr: 'Délier' },
  SelectPair:          { es: 'Selecciona el ejercicio pareja',   en: 'Select pair exercise',      fr: "Sélectionner l'exercice partenaire" },
  NoExercisesAvailable: { es: 'No hay ejercicios disponibles', en: 'No exercises available',    fr: "Aucun exercice disponible" },

  // === Tempo / Grip / Notes ===
  Tempo:           { es: 'Tempo',             en: 'Tempo',            fr: 'Tempo' },
  TempoPositive:   { es: 'Fase positiva',     en: 'Positive phase',   fr: 'Phase positive' },
  TempoNegative:   { es: 'Fase negativa',     en: 'Negative phase',   fr: 'Phase négative' },
  TempoAsc:        { es: 'Asc',               en: 'Asc',              fr: 'Asc' },
  TempoDesc:       { es: 'Desc',              en: 'Desc',             fr: 'Desc' },
  TempoAscFull:    { es: 'Ascendente (concéntrica)', en: 'Ascending (concentric)', fr: 'Ascendant (concentrique)' },
  TempoDescFull:   { es: 'Descendente (excéntrica)', en: 'Descending (eccentric)', fr: 'Descendant (excentrique)' },
  Grip:            { es: 'Agarre',            en: 'Grip',             fr: 'Prise' },
  GripProne:       { es: 'Prono',             en: 'Prone',            fr: 'Pronation' },
  GripSupine:      { es: 'Supino',            en: 'Supine',           fr: 'Supination' },
  GripNeutral:     { es: 'Neutro',            en: 'Neutral',          fr: 'Neutre' },
  GripProno:       { es: 'Prono',             en: 'Prone',            fr: 'Pronation' },
  GripSupino:      { es: 'Supino',            en: 'Supine',           fr: 'Supination' },
  GripNeutro:      { es: 'Neutro',            en: 'Neutral',          fr: 'Neutre' },
  ExerciseNotes:   { es: 'Notas',             en: 'Notes',            fr: 'Notes' },

  // === PDF Import ===
  ImportPdf:       { es: 'Importar PDF',                          en: 'Import PDF',                      fr: 'Importer PDF' },
  SelectUser:      { es: 'Seleccionar usuario',                   en: 'Select user',                     fr: 'Sélectionner utilisateur' },
  SelectPdfFile:   { es: 'Seleccionar archivo PDF',               en: 'Select PDF file',                 fr: 'Sélectionner fichier PDF' },
  PdfFileEmpty:    { es: 'El archivo está vacío (0 KB). Suele pasar cuando el PDF no está descargado de iCloud: ábrelo primero en la app Archivos y vuelve a intentarlo.', en: 'The file is empty (0 KB). This usually happens when the PDF is not downloaded from iCloud: open it in the Files app first and try again.', fr: "Le fichier est vide (0 Ko). Cela arrive souvent quand le PDF n'est pas téléchargé depuis iCloud : ouvrez-le d'abord dans l'app Fichiers puis réessayez." },
  PdfFileUnreadable: { es: 'No se pudo leer el archivo. Vuelve a tocar "Seleccionar archivo" y elígelo de nuevo (si está en iCloud, ábrelo antes en la app Archivos).', en: 'Could not read the file. Tap "Choose file" and pick it again (if it lives in iCloud, open it in the Files app first).', fr: "Impossible de lire le fichier. Appuyez sur « Choisir un fichier » et sélectionnez-le à nouveau (s'il est dans iCloud, ouvrez-le d'abord dans l'app Fichiers)." },
  Importing:       { es: 'Importando rutinas...',                 en: 'Importing routines...',            fr: 'Importation des routines...' },
  ImportSuccess:   { es: 'Rutinas importadas correctamente',      en: 'Routines imported successfully',   fr: 'Routines importées avec succès' },
  ImportError:     { es: 'Error al importar',                     en: 'Import error',                     fr: "Erreur d'importation" },

  // === Copy Routines ===
  CopyRoutines:        { es: 'Copiar Rutinas',                          en: 'Copy Routines',                    fr: 'Copier Routines' },
  SourceUser:          { es: 'Usuario origen',                          en: 'Source User',                      fr: 'Utilisateur source' },
  TargetUser:          { es: 'Usuario destino',                         en: 'Target User',                      fr: 'Utilisateur cible' },
  CopyingRoutines:     { es: 'Copiando rutinas...',                     en: 'Copying routines...',              fr: 'Copie des routines...' },
  CopySuccess:         { es: 'Rutinas copiadas correctamente',          en: 'Routines copied successfully',     fr: 'Routines copiées avec succès' },
  SameUserError:       { es: 'El usuario origen y destino deben ser diferentes', en: 'Source and target users must be different', fr: 'Les utilisateurs source et cible doivent être différents' },
  ConfirmCopyRoutines: { es: '¿Copiar todas las rutinas? Las rutinas actuales del usuario destino serán reemplazadas.', en: 'Copy all routines? The target user current routines will be replaced.', fr: "Copier toutes les routines ? Les routines actuelles de l'utilisateur cible seront remplacées." },

  // === Impersonate ===
  LoginAs:           { es: 'Login',                                      en: 'Login',                             fr: 'Connexion' },
  ConfirmLoginAs:    { es: '¿Iniciar sesión como {0}? Se cerrará tu sesión actual.', en: 'Log in as {0}? Your current session will end.', fr: 'Se connecter en tant que {0} ? Votre session actuelle sera fermée.' },
  LeaveEmptyNoChange: { es: 'Dejar vacío para no cambiar',              en: 'Leave empty to keep current',       fr: 'Laisser vide pour ne pas changer' },
  DownloadDb:        { es: 'Descargar BD',                               en: 'Download DB',                       fr: 'Télécharger BD' },
  Downloading:       { es: 'Descargando...',                             en: 'Downloading...',                    fr: 'Téléchargement...' },

  // === Templates ===
  TabTemplates:          { es: 'Plantillas',                                 en: 'Templates',                         fr: 'Modèles' },
  RoutineTemplates:      { es: 'Plantillas de Rutinas',                      en: 'Routine Templates',                 fr: 'Modèles de Routines' },
  SaveTemplate:          { es: 'Guardar Plantilla',                          en: 'Save Template',                     fr: 'Enregistrer Modèle' },
  TemplateName:          { es: 'Nombre de la plantilla',                     en: 'Template name',                     fr: 'Nom du modèle' },
  TemplateDescription:   { es: 'Descripción (opcional)',                     en: 'Description (optional)',             fr: 'Description (optionnel)' },
  ApplyTemplate:         { es: 'Aplicar',                                    en: 'Apply',                             fr: 'Appliquer' },
  DeleteTemplate:        { es: 'Eliminar',                                   en: 'Delete',                            fr: 'Supprimer' },
  ConfirmDeleteTemplate: { es: '¿Eliminar esta plantilla?',                  en: 'Delete this template?',             fr: 'Supprimer ce modèle ?' },
  ConfirmApplyTemplate:  { es: '¿Aplicar esta plantilla a {0}? Sus rutinas actuales serán reemplazadas.', en: 'Apply this template to {0}? Their current routines will be replaced.', fr: 'Appliquer ce modèle à {0} ? Ses routines actuelles seront remplacées.' },
  SavingTemplate:        { es: 'Guardando...',                               en: 'Saving...',                         fr: 'Enregistrement...' },
  TemplateSaved:         { es: 'Plantilla guardada',                         en: 'Template saved',                    fr: 'Modèle enregistré' },
  TemplateApplied:       { es: 'Plantilla aplicada correctamente',           en: 'Template applied successfully',     fr: 'Modèle appliqué avec succès' },
  TemplateDeleted:       { es: 'Plantilla eliminada',                        en: 'Template deleted',                  fr: 'Modèle supprimé' },
  NoTemplates:           { es: 'No hay plantillas guardadas',                en: 'No saved templates',                fr: 'Aucun modèle enregistré' },
  ViewDetails:           { es: 'Ver',                                        en: 'View',                              fr: 'Voir' },
  SelectSourceUser:      { es: 'Seleccionar usuario origen',                 en: 'Select source user',                fr: "Sélectionner l'utilisateur source" },
  Exercises:             { es: 'ejercicios',                                 en: 'exercises',                         fr: 'exercices' },

  // === Activation ===
  CheckYourEmail:       { es: 'Revisa tu email',                                en: 'Check your email',                   fr: 'Vérifiez votre e-mail' },
  ActivationEmailSent:  { es: 'Te hemos enviado un email con un enlace para activar tu cuenta. Revisa tu bandeja de entrada (y spam).', en: 'We sent you an email with a link to activate your account. Check your inbox (and spam).', fr: "Nous vous avons envoyé un e-mail avec un lien pour activer votre compte. Vérifiez votre boîte de réception (et spam)." },
  ResendActivation:     { es: 'Reenviar email de activación',                   en: 'Resend activation email',             fr: "Renvoyer l'e-mail d'activation" },
  ActivationResent:     { es: 'Email de activación reenviado',                  en: 'Activation email resent',             fr: "E-mail d'activation renvoyé" },
  BackToLogin:          { es: 'Volver al login',                                en: 'Back to login',                      fr: 'Retour à la connexion' },
  Active:               { es: 'Activo',                                         en: 'Active',                             fr: 'Actif' },
  Inactive:             { es: 'Inactivo',                                       en: 'Inactive',                           fr: 'Inactif' },
  AccountNotActivated:  { es: 'Cuenta no activada',                             en: 'Account not activated',              fr: 'Compte non activé' },

  // === Password ===
  PwdMinLength:  { es: 'Mínimo 8 caracteres',             en: 'At least 8 characters',           fr: 'Au moins 8 caractères' },
  PwdUppercase:  { es: 'Una letra mayúscula',              en: 'One uppercase letter',            fr: 'Une lettre majuscule' },
  PwdLowercase:  { es: 'Una letra minúscula',              en: 'One lowercase letter',            fr: 'Une lettre minuscule' },
  PwdDigit:      { es: 'Un dígito',                        en: 'One digit',                       fr: 'Un chiffre' },
  PwdSpecial:    { es: 'Un carácter especial',             en: 'One special character',           fr: 'Un caractère spécial' },

  // === Measurements ===
  TabMeasurements:  { es: 'Medidas',                    en: 'Measurements',       fr: 'Mesures' },
  MyMeasurements:   { es: 'Mis Medidas',                en: 'My Measurements',    fr: 'Mes Mesures' },
  AddMeasurement:   { es: 'Registrar medida',           en: 'Add measurement',    fr: 'Ajouter mesure' },
  MeasWeight:       { es: 'Peso (kg)',                   en: 'Weight (kg)',         fr: 'Poids (kg)' },
  MeasHeight:       { es: 'Altura (cm)',                 en: 'Height (cm)',         fr: 'Taille (cm)' },
  MeasChest:        { es: 'Pecho (cm)',                  en: 'Chest (cm)',          fr: 'Poitrine (cm)' },
  MeasWaist:        { es: 'Cintura (cm)',                en: 'Waist (cm)',          fr: 'Taille (cm)' },
  MeasHips:         { es: 'Cadera (cm)',                 en: 'Hips (cm)',           fr: 'Hanches (cm)' },
  MeasBicepL:       { es: 'Bíceps izq (cm)',             en: 'Bicep L (cm)',        fr: 'Biceps G (cm)' },
  MeasBicepR:       { es: 'Bíceps der (cm)',             en: 'Bicep R (cm)',        fr: 'Biceps D (cm)' },
  MeasThighL:       { es: 'Muslo izq (cm)',              en: 'Thigh L (cm)',        fr: 'Cuisse G (cm)' },
  MeasThighR:       { es: 'Muslo der (cm)',              en: 'Thigh R (cm)',        fr: 'Cuisse D (cm)' },
  MeasCalfL:        { es: 'Gemelo izq (cm)',             en: 'Calf L (cm)',         fr: 'Mollet G (cm)' },
  MeasCalfR:        { es: 'Gemelo der (cm)',             en: 'Calf R (cm)',         fr: 'Mollet D (cm)' },
  MeasNeck:         { es: 'Cuello (cm)',                 en: 'Neck (cm)',           fr: 'Cou (cm)' },
  MeasBodyFat:      { es: 'Grasa corporal (%)',          en: 'Body fat (%)',        fr: 'Graisse (%)',  },
  MeasNotes:        { es: 'Notas',                       en: 'Notes',               fr: 'Notes' },
  NoMeasurements:   { es: 'Sin medidas registradas',     en: 'No measurements yet', fr: 'Aucune mesure' },
  MeasHistory:      { es: 'Historial de medidas',        en: 'Measurement history', fr: 'Historique des mesures' },
  MeasSelectFields: { es: 'Campos a registrar',           en: 'Fields to record',    fr: 'Champs à enregistrer' },
  MeasSaved:        { es: 'Medida guardada',             en: 'Measurement saved',   fr: 'Mesure enregistrée' },
  ConfirmDeleteMeas:{ es: '¿Eliminar esta medida?',      en: 'Delete this measurement?', fr: 'Supprimer cette mesure ?' },

  // === Auto-update ===
  AppUpdated:    { es: 'Aplicación actualizada',                                  en: 'App Updated',                                            fr: 'Application mise à jour' },
  AppUpdatedMsg: { es: 'Hay una nueva versión disponible. ¿Reiniciar ahora?',     en: 'A new version is available. Restart now?',                fr: 'Une nouvelle version est disponible. Redémarrer maintenant ?' },
  UpdateNow:     { es: 'Reiniciar',                                               en: 'Restart',                                                fr: 'Redémarrer' },
  Later:         { es: 'Más tarde',                                               en: 'Later',                                                  fr: 'Plus tard' },

  // === Language ===
  Language:       { es: 'Idioma',              en: 'Language',          fr: 'Langue' },
  SelectLanguage: { es: 'Seleccionar idioma',  en: 'Select language',  fr: 'Sélectionner la langue' },

  // === Theme ===
  Theme:      { es: 'Tema',        en: 'Theme',      fr: 'Thème' },
  ThemeAuto:  { es: 'Auto',        en: 'Auto',        fr: 'Auto' },
  ThemeLight: { es: 'Claro',       en: 'Light',       fr: 'Clair' },
  ThemeDark:  { es: 'Oscuro',      en: 'Dark',        fr: 'Sombre' },

  FontSize:   { es: 'Tamaño de letra', en: 'Font Size', fr: 'Taille du texte' },

  // === 2FA ===
  TwoFactorAuth:         { es: 'Autenticación en dos pasos',      en: 'Two-factor authentication',     fr: 'Authentification à deux facteurs' },
  Enable2FA:             { es: 'Activar 2FA',                     en: 'Enable 2FA',                    fr: 'Activer 2FA' },
  Disable2FA:            { es: 'Desactivar 2FA',                  en: 'Disable 2FA',                   fr: 'Désactiver 2FA' },
  TwoFAEnabled:          { es: '2FA activado',                    en: '2FA enabled',                   fr: '2FA activé' },
  TwoFADisabled:         { es: '2FA desactivado',                 en: '2FA disabled',                  fr: '2FA désactivé' },
  ScanQRCode:            { es: 'Escanea este código QR con tu app authenticator (Google Authenticator, Authy, etc.)',
                           en: 'Scan this QR code with your authenticator app (Google Authenticator, Authy, etc.)',
                           fr: 'Scannez ce QR code avec votre application d\'authentification (Google Authenticator, Authy, etc.)' },
  ManualEntry:           { es: 'O introduce este código manualmente:',
                           en: 'Or enter this code manually:',
                           fr: 'Ou entrez ce code manuellement :' },
  VerificationCode:      { es: 'Código de verificación',          en: 'Verification code',             fr: 'Code de vérification' },
  EnterCodeFromApp:      { es: 'Introduce el código de 6 dígitos de tu app',
                           en: 'Enter the 6-digit code from your app',
                           fr: 'Entrez le code à 6 chiffres de votre application' },
  RecoveryCodes:         { es: 'Códigos de recuperación',         en: 'Recovery codes',                fr: 'Codes de récupération' },
  RecoveryCodesWarning:  { es: 'Guarda estos códigos en un lugar seguro. Cada código solo se puede usar una vez. Si pierdes acceso a tu app authenticator, podrás usar estos códigos para iniciar sesión.',
                           en: 'Save these codes in a safe place. Each code can only be used once. If you lose access to your authenticator app, you can use these codes to sign in.',
                           fr: 'Conservez ces codes dans un endroit sûr. Chaque code ne peut être utilisé qu\'une seule fois. Si vous perdez l\'accès à votre application d\'authentification, vous pouvez utiliser ces codes pour vous connecter.' },
  UseRecoveryCode:       { es: 'Usar código de recuperación',     en: 'Use recovery code',             fr: 'Utiliser un code de récupération' },
  InvalidCode:           { es: 'Código inválido',                 en: 'Invalid code',                  fr: 'Code invalide' },
  EnterPasswordToDisable:{ es: 'Introduce tu contraseña para desactivar 2FA',
                           en: 'Enter your password to disable 2FA',
                           fr: 'Entrez votre mot de passe pour désactiver 2FA' },
  TwoFAVerification:     { es: 'Verificación en dos pasos',       en: 'Two-step verification',         fr: 'Vérification en deux étapes' },
  CopiedToClipboard:     { es: 'Copiado al portapapeles',         en: 'Copied to clipboard',           fr: 'Copié dans le presse-papiers' },
  Verify:                { es: 'Verificar',                      en: 'Verify',                        fr: 'Vérifier' },
  Copy:                  { es: 'Copiar',                         en: 'Copy',                          fr: 'Copier' },

  // === Home ===
  Welcome:         { es: 'Hola, {0}!',                         en: 'Hello, {0}!',                     fr: 'Bonjour, {0} !' },
  ResumeWorkout:   { es: 'Continuar entrenamiento',              en: 'Resume workout',                  fr: "Reprendre l'entraînement" },
  ResumeWorkoutDetail: { es: '{0} · ejercicio {1}, serie {2}',    en: '{0} · exercise {1}, set {2}',     fr: '{0} · exercice {1}, série {2}' },
  DiscardWorkout:  { es: 'Descartar entrenamiento en curso',      en: 'Discard workout in progress',     fr: "Abandonner l'entraînement en cours" },
  DiscardWorkoutConfirm: { es: '¿Descartar el entrenamiento a medias? Se perderá lo que no hayas finalizado.', en: 'Discard the unfinished workout? Anything not finished will be lost.', fr: "Abandonner l'entraînement inachevé ? Ce qui n'est pas terminé sera perdu." },
  GoToRoutines:    { es: 'Ir a mis rutinas',                    en: 'Go to my routines',               fr: 'Aller à mes routines' },
  RestPushNudge:       { es: 'Avisarme aunque bloquee el móvil', en: 'Alert me even with the phone locked', fr: 'M’avertir même téléphone verrouillé' },
  RestPushNudgeOn:     { es: 'Activado: ya puedes bloquear el móvil, te avisaremos al terminar.', en: 'On: you can lock your phone now, we will alert you when it ends.', fr: 'Activé : vous pouvez verrouiller le téléphone, nous vous avertirons à la fin.' },
  DontShowAgain:       { es: 'No volver a mostrar', en: "Don't show again", fr: 'Ne plus afficher' },
  RestPushSetting:     { es: 'Aviso de fin de descanso con el móvil bloqueado', en: 'Rest-over alert with the phone locked', fr: 'Alerte de fin de repos téléphone verrouillé' },
  RestPushSettingDesc: { es: 'Recibe una notificación cuando termina el descanso, aunque hayas bloqueado la pantalla.', en: 'Get a notification when your rest ends, even with the screen locked.', fr: "Recevez une notification à la fin du repos, même écran verrouillé." },
  RestPushOn:          { es: '✓ Activado. Prueba a bloquear el móvil durante un descanso.', en: '✓ On. Try locking your phone during a rest.', fr: '✓ Activé. Essayez de verrouiller le téléphone pendant un repos.' },
  RestPushTest:        { es: 'Enviar notificación de prueba', en: 'Send test notification', fr: 'Envoyer une notification de test' },
  RestPushTestBody:    { es: 'Así te avisaremos al terminar cada descanso.', en: 'This is how we will alert you when each rest ends.', fr: 'Voici comment vous serez averti à la fin de chaque repos.' },
  RestPushTestSent:    { es: '✓ Enviada. Debería aparecer en unos segundos.', en: '✓ Sent. It should appear within a few seconds.', fr: '✓ Envoyée. Elle devrait apparaître dans quelques secondes.' },
  RestPushInstall:     { es: 'En iPhone solo funciona con la app instalada: en Safari pulsa Compartir → «Añadir a pantalla de inicio» y abre FitCycle desde ese icono.', en: 'On iPhone this only works with the app installed: in Safari tap Share → "Add to Home Screen" and open FitCycle from that icon.', fr: "Sur iPhone, cela ne marche qu'avec l'app installée : dans Safari, Partager → « Sur l'écran d'accueil », puis ouvrez FitCycle depuis cette icône." },
  RestPushUnsupported: { es: 'Este navegador no admite notificaciones.', en: 'This browser does not support notifications.', fr: 'Ce navigateur ne prend pas en charge les notifications.' },
  RestPushDenied:      { es: 'Las notificaciones están bloqueadas. Actívalas en Ajustes → Notificaciones → FitCycle y vuelve a intentarlo.', en: 'Notifications are blocked. Enable them in Settings → Notifications → FitCycle and try again.', fr: 'Les notifications sont bloquées. Activez-les dans Réglages → Notifications → FitCycle puis réessayez.' },
  TutWorkoutTip15:     { es: 'Con el móvil bloqueado el iPhone congela la app y el cronómetro no puede sonar. Pulsa «Avisarme aunque bloquee el móvil» en la pantalla del descanso (o actívalo en Cuenta) y te llegará una notificación al acabar cada descanso (en iPhone, con la app instalada en la pantalla de inicio).', en: 'With the phone locked, iPhone freezes the app so the timer cannot ring. Tap "Alert me even with the phone locked" on the rest screen (or turn it on in Account) and you will get a notification when each rest ends (on iPhone, with the app installed on the Home Screen).', fr: "Téléphone verrouillé, l'iPhone gèle l'app et le minuteur ne peut pas sonner. Touchez « M’avertir même téléphone verrouillé » sur l’écran de repos (ou activez-le dans Compte) pour recevoir une notification à la fin de chaque repos (sur iPhone, avec l'app installée sur l'écran d'accueil)." },
  ProgressPhotos:  { es: 'Fotos de progreso',                   en: 'Progress photos',                 fr: 'Photos de progression' },
  PhotosPrivate:   { es: 'Solo tú puedes verlas. Se guardan reducidas y sin datos de ubicación.', en: 'Only you can see them. Stored resized and without location data.', fr: 'Vous seul pouvez les voir. Stockées réduites et sans données de localisation.' },
  AddPhoto:        { es: 'Añadir foto',                         en: 'Add photo',                       fr: 'Ajouter une photo' },
  SavePhoto:       { es: 'Guardar foto',                        en: 'Save photo',                      fr: 'Enregistrer la photo' },
  PhotoDate:       { es: 'Fecha',                               en: 'Date',                            fr: 'Date' },
  PhotoPose:       { es: 'Postura',                             en: 'Pose',                            fr: 'Pose' },
  PoseFront:       { es: 'Frente',                              en: 'Front',                           fr: 'Face' },
  PoseSide:        { es: 'Perfil',                              en: 'Side',                            fr: 'Profil' },
  PoseBack:        { es: 'Espalda',                             en: 'Back',                            fr: 'Dos' },
  Uploading:       { es: 'Subiendo…',                           en: 'Uploading…',                      fr: 'Envoi…' },
  ComparePhotos:   { es: 'Comparar',                            en: 'Compare',                         fr: 'Comparer' },
  Before:          { es: 'Antes',                               en: 'Before',                          fr: 'Avant' },
  After:           { es: 'Después',                             en: 'After',                           fr: 'Après' },
  NoPhotoForPose:  { es: 'Sin foto en esta postura',            en: 'No photo for this pose',          fr: 'Pas de photo pour cette pose' },
  DeletePhotoConfirm: { es: '¿Borrar esta foto? No se puede deshacer.', en: 'Delete this photo? This cannot be undone.', fr: 'Supprimer cette photo ? Action irréversible.' },
  PhotoUnreadable: { es: 'No se ha podido leer la imagen.',     en: 'Could not read the image.',       fr: "Impossible de lire l'image." },
  NoPhotosYet:     { es: 'Aún no tienes fotos. Hazte una de frente, perfil y espalda cada 2–4 semanas, con la misma luz, ropa y postura: así se ve la evolución que la báscula no muestra.', en: 'No photos yet. Take front, side and back shots every 2–4 weeks with the same light, clothes and pose: they show the changes the scale does not.', fr: "Pas encore de photos. Prenez-en de face, de profil et de dos toutes les 2 à 4 semaines, même lumière, tenue et pose : elles montrent ce que la balance ne montre pas." },
  LastWeek:        { es: 'Semana pasada',                       en: 'Last week',                       fr: 'Semaine dernière' },
  MgVolumeTitle:   { es: 'Volumen semanal (series por grupo)',  en: 'Weekly volume (sets per group)',  fr: 'Volume hebdo (séries par groupe)' },
  MgVolumeEmpty:   { es: 'No hay series registradas esta semana.', en: 'No sets logged this week.',      fr: 'Aucune série enregistrée cette semaine.' },
  MgVolumeRange:   { es: 'Rango orientativo {0}–{1} series/semana', en: 'Reference range {0}–{1} sets/week', fr: 'Plage indicative {0}–{1} séries/semaine' },
  MgVolumeTotal:   { es: '{0} series en total',                 en: '{0} sets in total',               fr: '{0} séries au total' },
  MgVolumeLow:     { es: 'Por debajo',                          en: 'Below',                           fr: 'En dessous' },
  MgVolumeOk:      { es: 'En rango',                            en: 'In range',                        fr: 'Dans la plage' },
  MgVolumeHigh:    { es: 'Por encima',                          en: 'Above',                           fr: 'Au-dessus' },
  MgVolumeVsPrevSoFar: { es: 'vs. semana pasada a estas alturas', en: 'vs. last week at this point', fr: 'vs semaine dernière au même moment' },
  MgVolumeVsPrev:  { es: 'vs. semana anterior',                 en: 'vs. previous week',               fr: 'vs semaine précédente' },
  RirLabel:        { es: 'Esfuerzo (RIR)',                      en: 'Effort (RIR)',                    fr: 'Effort (RIR)' },
  RirTooltip:      { es: 'RIR: repeticiones que te quedaban en reserva al terminar la serie (0 = al fallo). Opcional.', en: 'RIR: reps you had left in the tank when you finished the set (0 = to failure). Optional.', fr: "RIR : répétitions qu'il vous restait en réserve à la fin de la série (0 = à l'échec). Facultatif." },
  WarmupTitle:     { es: 'Calentamiento',                       en: 'Warm-up',                         fr: 'Échauffement' },
  WarmupNote:      { es: 'Toca cada serie al hacerla. No cuentan como series del entrenamiento.', en: 'Tap each set when done. They do not count as workout sets.', fr: "Touchez chaque série une fois faite. Elles ne comptent pas comme séries d'entraînement." },
  WarmupSetting:   { es: 'Series de calentamiento automáticas', en: 'Automatic warm-up sets',          fr: "Séries d'échauffement automatiques" },
  WarmupSettingDesc: { es: 'Antes de la primera serie de cada ejercicio (desde 20 kg) se proponen series de aproximación al peso de trabajo.', en: 'Before the first set of each exercise (from 20 kg) you get ramp-up sets towards your working weight.', fr: "Avant la première série de chaque exercice (dès 20 kg), des séries d'approche vers la charge de travail sont proposées." },
  TodayStart:      { es: 'Empezar entrenamiento',               en: 'Start workout',                   fr: "Commencer l'entraînement" },
  TodayAgain:      { es: 'Entrenar de nuevo',                   en: 'Train again',                     fr: 'Refaire la séance' },
  TodayDone:       { es: 'Hecho hoy',                           en: 'Done today',                      fr: "Fait aujourd'hui" },
  TodayMeta:       { es: '{0} ejercicios · {1} series',         en: '{0} exercises · {1} sets',        fr: '{0} exercices · {1} séries' },
  TodayMore:       { es: '+{0} más',                            en: '+{0} more',                       fr: '+{0} de plus' },
  TodayRestDay:    { es: 'Día de descanso',                     en: 'Rest day',                        fr: 'Jour de repos' },
  TodayNext:       { es: 'Próximo entrenamiento: {0}',          en: 'Next workout: {0}',               fr: 'Prochaine séance : {0}' },
  TodayNoRoutine:  { es: 'Aún no tienes una rutina',            en: "You don't have a routine yet",    fr: "Vous n'avez pas encore de routine" },
  TodayCreateRoutine: { es: 'Crear mi rutina',                  en: 'Create my routine',               fr: 'Créer ma routine' },
  ViewRoutine:     { es: 'Ver rutina',                          en: 'View routine',                    fr: 'Voir la routine' },
  QuickRoutines:   { es: 'Rutinas',                             en: 'Routines',                        fr: 'Routines' },
  QuickStats:      { es: 'Estadísticas',                        en: 'Statistics',                      fr: 'Statistiques' },
  QuickGuide:      { es: 'Guía',                                en: 'Guide',                           fr: 'Guide' },
  ViewStats:       { es: 'Ver estadísticas',                    en: 'View statistics',                 fr: 'Voir les statistiques' },
  LastWorkout:     { es: 'Último entreno',                      en: 'Last workout',                    fr: 'Dernier entraînement' },
  Streak:          { es: 'Racha',                               en: 'Streak',                          fr: 'Série' },
  Today:           { es: 'Hoy',                                 en: 'Today',                           fr: "Aujourd'hui" },
  Yesterday:       { es: 'Ayer',                                en: 'Yesterday',                       fr: 'Hier' },

  // === EditDay extras ===
  ShowSets:        { es: 'Ver series',                          en: 'Show sets',                       fr: 'Voir séries' },
  HideSets:        { es: 'Ocultar series',                      en: 'Hide sets',                       fr: 'Masquer séries' },

  // === Templates extras ===
  Days:            { es: 'días',                                en: 'days',                            fr: 'jours' },

  // === Measurements extras ===
  BMI:             { es: 'IMC',                                 en: 'BMI',                             fr: 'IMC' },
  BMIValue:        { es: 'Tu IMC: {0}',                         en: 'Your BMI: {0}',                   fr: 'Votre IMC : {0}' },
  Underweight:     { es: 'Bajo peso',                           en: 'Underweight',                     fr: 'Insuffisance pondérale' },
  NormalWeight:    { es: 'Peso normal',                         en: 'Normal weight',                   fr: 'Poids normal' },
  Overweight:      { es: 'Sobrepeso',                           en: 'Overweight',                      fr: 'Surpoids' },
  Obese:           { es: 'Obesidad',                            en: 'Obese',                           fr: 'Obésité' },
  MeasTrend:       { es: 'Tendencia',                           en: 'Trend',                           fr: 'Tendance' },
  SelectField:     { es: 'Seleccionar campo',                   en: 'Select field',                    fr: 'Sélectionner champ' },

  // === Summary extras ===
  NewPR:           { es: '¡Nuevo récord personal!',             en: 'New personal record!',            fr: 'Nouveau record personnel !' },
  PRExercise:      { es: '{0}: {1} kg',                         en: '{0}: {1} kg',                     fr: '{0} : {1} kg' },
  OneRM:           { es: '1RM',                                  en: '1RM',                             fr: '1RM' },
  OneRMTooltip:    { es: 'Repetición máxima estimada (fórmula Epley)', en: 'Estimated 1-rep max (Epley formula)', fr: 'Max estimé à 1 rép (formule Epley)' },
  StreakDays:      { es: 'días seguidos',                        en: 'days in a row',                   fr: 'jours d\'affilée' },
  StreakCelebration: { es: '¡Sigue así! Llevas un buen ritmo.', en: 'Keep going! Great pace.',         fr: 'Continue ! Bon rythme.' },
  LetsGo:          { es: '¡A por más!',                          en: "Let's go!",                       fr: 'Allons-y !' },
  CalendarTitle:   { es: 'Calendario',                            en: 'Calendar',                        fr: 'Calendrier' },
  CalendarSubtitle:{ es: 'Tus entrenamientos del mes',            en: 'Your workouts this month',        fr: 'Vos entraînements du mois' },
  PreviousMonth:   { es: 'Mes anterior',                           en: 'Previous month',                  fr: 'Mois précédent' },
  NextMonth:       { es: 'Mes siguiente',                          en: 'Next month',                      fr: 'Mois suivant' },
  WorkoutDone:     { es: 'Entrenado',                              en: 'Worked out',                      fr: 'Entraîné' },
  Today:           { es: 'Hoy',                                    en: 'Today',                           fr: 'Aujourd\'hui' },
  DaysActive:      { es: 'días activos',                           en: 'active days',                     fr: 'jours actifs' },
  AchievementsTitle:{ es: 'Logros',                                 en: 'Achievements',                    fr: 'Réussites' },
  ProgressionSuggest:{ es: '↑ Sube {0} kg ({1} kg)',                en: '↑ Add {0} kg ({1} kg)',           fr: '↑ Ajouter {0} kg ({1} kg)' },
  SetHintProgress:   { es: 'Última vez {0} kg × {1} ✓ → prueba {2} kg', en: 'Last time {0} kg × {1} ✓ → try {2} kg', fr: 'Dernière fois {0} kg × {1} ✓ → essayez {2} kg' },
  SetHintRepeat:     { es: 'Última vez {0} kg × {1} → repite {2} kg',   en: 'Last time {0} kg × {1} → repeat {2} kg', fr: 'Dernière fois {0} kg × {1} → répétez {2} kg' },
  SetHintTooltip:    { es: 'Doble progresión: si completaste las reps marcadas, sube peso; si no, repite. Con el RIR de la última vez se afina: RIR 0 repite, RIR 1-2 sube un salto, RIR 3 o más sube dos. Toca para aplicar a esta serie.', en: 'Double progression: completed the target reps → add weight; otherwise repeat. Last time\'s RIR fine-tunes it: RIR 0 repeats, RIR 1-2 adds one step, RIR 3+ adds two. Tap to apply to this set.', fr: "Double progression : répétitions atteintes → ajoutez du poids ; sinon répétez. Le RIR de la dernière fois affine : RIR 0 répète, RIR 1-2 ajoute un palier, RIR 3+ en ajoute deux. Touchez pour appliquer à cette série." },
  ExerciseHistory:   { es: 'Historial',                              en: 'History',                         fr: 'Historique' },
  SessionVolume:     { es: 'Volumen',                                en: 'Volume',                          fr: 'Volume' },
  VsPrevSession:     { es: 'Comparado con {0}',                      en: 'Compared to {0}',                 fr: 'Comparé à {0}' },
  NewRecordLive:     { es: '🏆 ¡Récord! {0} — {1} kg (antes {2} kg)', en: '🏆 New record! {0} — {1} kg (was {2} kg)', fr: '🏆 Record ! {0} — {1} kg (avant {2} kg)' },
  NoHistoryYet:      { es: 'Aún no hay registros de este ejercicio', en: 'No records of this exercise yet', fr: "Pas encore d'historique pour cet exercice" },
  NextUp:            { es: 'Próxima serie',                          en: 'Next set',                        fr: 'Série suivante' },
  SkipRest:          { es: 'Siguiente sin descanso',                 en: 'Next without rest',               fr: 'Suivant sans repos' },
  PlateCalc:         { es: 'Calculadora de discos',                  en: 'Plate calculator',                fr: 'Calculateur de disques' },
  PlateCalcTarget:   { es: 'Peso objetivo (kg)',                     en: 'Target weight (kg)',              fr: 'Poids cible (kg)' },
  PlateCalcBar:      { es: 'Barra',                                  en: 'Bar',                             fr: 'Barre' },
  PlateCalcPerSide:  { es: 'Por cada lado',                          en: 'Per side',                        fr: 'De chaque côté' },
  PlateCalcPlates:   { es: 'Discos de tu gimnasio (toca para activar o quitar)', en: 'Plates at your gym (tap to toggle)', fr: 'Disques de ta salle (touche pour activer ou retirer)' },
  PlateCalcEmptyBar: { es: 'Solo la barra, sin discos',              en: 'Just the bar, no plates',         fr: 'Juste la barre, sans disques' },
  PlateCalcShort:    { es: 'No se puede clavar con esos discos: te quedas en {0} kg (faltan {1} kg)', en: "Can't load it exactly with those plates: you reach {0} kg ({1} kg short)", fr: 'Impossible de charger exactement : tu atteins {0} kg (il manque {1} kg)' },
  PlateCalcBelowBar: { es: 'El objetivo es menor que la barra ({0} kg)', en: 'Target is below the bar ({0} kg)', fr: 'Le poids cible est inférieur à la barre ({0} kg)' },
  MyNote:            { es: 'Mi nota',                                en: 'My note',                         fr: 'Ma note' },
  AddMyNote:         { es: '+ 📝 Mi nota',                           en: '+ 📝 My note',                    fr: '+ 📝 Ma note' },
  MyNotePlaceholder: { es: 'Ej.: asiento en posición 4, agarre ancho me va mejor…', en: 'E.g.: seat at position 4, wide grip works better…', fr: 'Ex. : siège en position 4, prise large plus confortable…' },
  MyNoteHint:        { es: 'Solo la ves tú y te aparecerá cada vez que llegues a este ejercicio.', en: 'Only you can see it; it shows up every time you reach this exercise.', fr: "Toi seul la vois ; elle apparaîtra chaque fois que tu arriveras à cet exercice." },
  TempoMetronome:    { es: 'Metrónomo de tempo',                     en: 'Tempo metronome',                 fr: 'Métronome de tempo' },
  BiweeklyLabel:     { es: 'Alternar cada 2 semanas con:',           en: 'Alternate every 2 weeks with:',   fr: 'Alterner toutes les 2 semaines avec :' },
  BiweeklyNone:      { es: '— sin alternancia —',                    en: '— no alternation —',              fr: '— sans alternance —' },
  BiweeklyShort:     { es: 'Quincenal',                              en: 'Biweekly',                        fr: 'Bimensuel' },
  BiweeklyTooltip:   { es: 'El ejercicio alterna con otro cada 2 semanas; cada variante guarda su propio historial de pesos.', en: 'The exercise alternates with another every 2 weeks; each variant keeps its own weight history.', fr: "L'exercice alterne avec un autre toutes les 2 semaines ; chaque variante garde son propre historique." },
  BiweeklyWorkoutBadge: { es: 'Alterna quincenalmente con {0}',      en: 'Alternates biweekly with {0}',    fr: 'Alterne toutes les 2 semaines avec {0}' },
  ProgressionTooltip:{ es: 'Completaste todas las series. Sube el peso.', en: 'You completed all sets. Time to add weight.', fr: 'Toutes les séries terminées. Augmentez le poids.' },
  Demo:            { es: 'Demo',                                   en: 'Demo',                            fr: 'Démo' },
  NoVideoForExercise:{ es: 'No hay vídeo configurado',             en: 'No video configured',             fr: 'Aucune vidéo configurée' },
  YouTubeUrlLabel: { es: 'URL de YouTube',                         en: 'YouTube URL',                     fr: 'URL YouTube' },
  Close:           { es: 'Cerrar',                                  en: 'Close',                           fr: 'Fermer' },
  ExportCsv:       { es: 'Exportar entrenamientos (CSV)',          en: 'Export workouts (CSV)',           fr: 'Exporter entraînements (CSV)' },
  FormTips:        { es: 'Consejos',                                en: 'Tips',                            fr: 'Conseils' },
  Technique:       { es: 'Técnica',                                  en: 'Technique',                       fr: 'Technique' },
  CommonError:     { es: 'Error común',                              en: 'Common mistake',                  fr: 'Erreur courante' },
  Breathing:       { es: 'Respiración',                              en: 'Breathing',                       fr: 'Respiration' },
  BodyComposition: { es: 'Composición corporal',                    en: 'Body composition',                fr: 'Composition corporelle' },
  LeanMass:        { es: 'Masa magra',                               en: 'Lean mass',                       fr: 'Masse maigre' },
  FatMass:         { es: 'Masa grasa',                               en: 'Fat mass',                        fr: 'Masse grasse' },
  Next:            { es: 'Siguiente',                                en: 'Next',                            fr: 'Suivant' },
  OnbWelcomeTitle: { es: '¡Bienvenido a FitCycle!',                 en: 'Welcome to FitCycle!',            fr: 'Bienvenue sur FitCycle !' },
  OnbWelcomeDesc:  { es: 'Configura tu perfil en 4 pasos para personalizar tu experiencia.', en: 'Set up your profile in 4 steps to personalize your experience.', fr: 'Configurez votre profil en 4 étapes pour une expérience personnalisée.' },
  OnbStart:        { es: 'Empezar',                                  en: 'Start',                           fr: 'Commencer' },
  OnbSkip:         { es: 'Saltar configuración',                     en: 'Skip setup',                      fr: 'Passer la configuration' },
  OnbGoalTitle:    { es: '¿Cuál es tu objetivo?',                    en: 'What is your goal?',              fr: 'Quel est votre objectif ?' },
  OnbGoalDesc:     { es: 'Esto nos ayuda a sugerirte rutinas y progresiones.', en: 'This helps us suggest routines and progressions.', fr: 'Cela nous aide à suggérer des routines et des progressions.' },
  OnbLevelTitle:   { es: '¿Cuál es tu nivel?',                       en: 'What is your level?',             fr: 'Quel est votre niveau ?' },
  OnbLevelDesc:    { es: 'Ajustaremos los descansos y las cargas sugeridas.', en: 'We\'ll adjust rest times and suggested loads.', fr: 'Nous ajusterons les temps de repos et les charges suggérées.' },
  OnbDaysTitle:    { es: '¿Cuántos días entrenas?',                  en: 'How many days do you train?',     fr: 'Combien de jours entraînez-vous ?' },
  OnbDaysDesc:     { es: 'Te ayudará a planificar la rutina semanal.', en: 'Helps us plan your weekly routine.', fr: 'Cela aide à planifier votre routine hebdomadaire.' },
  OnbDaysShort:    { es: 'días',                                     en: 'days',                            fr: 'jours' },
  OnbReadyTitle:   { es: '¡Todo listo!',                             en: 'All set!',                        fr: 'Tout est prêt !' },
  OnbReadyDesc:    { es: 'Podemos generar tu primera rutina automáticamente con IA, o puedes empezar de cero.', en: 'We can generate your first routine automatically with AI, or you can start from scratch.', fr: 'Nous pouvons générer votre première routine automatiquement avec l\'IA, ou commencez de zéro.' },
  OnbGenerate:     { es: 'Generar mi rutina con IA',                 en: 'Generate my routine with AI',     fr: 'Générer ma routine avec IA' },
  OnbFinishNoGen:  { es: 'Empezar desde cero',                       en: 'Start from scratch',              fr: 'Commencer de zéro' },
  OnbGenerateDone: { es: 'Rutina sugerida. Revísala en la pestaña IA y aplícala si te gusta.', en: 'Routine suggested. Review it on the AI tab and apply if you like it.', fr: 'Routine suggérée. Vérifiez-la dans l\'onglet IA et appliquez si vous l\'aimez.' },

  // === Admin Panel ===
  AdminPanel:          { es: 'Panel Admin',                              en: 'Admin Panel',                       fr: 'Panneau Admin' },
  SqlConsole:          { es: 'Consola SQL',                              en: 'SQL Console',                       fr: 'Console SQL' },
  ExecuteQuery:        { es: 'Ejecutar',                                 en: 'Execute',                           fr: 'Exécuter' },
  NoResults:           { es: 'Sin resultados',                           en: 'No results',                        fr: 'Aucun résultat' },
  Rows:                { es: 'filas',                                    en: 'rows',                              fr: 'lignes' },
  Truncated:           { es: 'truncado a 500',                           en: 'truncated to 500',                  fr: 'tronqué à 500' },
  Backups:             { es: 'Backups',                                  en: 'Backups',                           fr: 'Sauvegardes' },
  CreateBackup:        { es: 'Crear Backup',                             en: 'Create Backup',                     fr: 'Créer Sauvegarde' },
  OffsiteBackups:      { es: 'Copia fuera del servidor (por email)', en: 'Off-site copy (by email)', fr: 'Copie hors serveur (par e-mail)' },
  OffsiteEvery:        { es: 'Frecuencia: cada {0} días',                en: 'Frequency: every {0} days',         fr: 'Fréquence : tous les {0} jours' },
  OffsiteNext:         { es: 'Próxima copia: {0}',                       en: 'Next copy: {0}',                    fr: 'Prochaine copie : {0}' },
  OffsiteSoon:         { es: 'en la próxima hora',                    en: 'within the next hour',             fr: 'dans l\'heure' },
  OffsiteRecipient:    { es: 'Se envía a: {0}',                          en: 'Sent to: {0}',                      fr: 'Envoyée à : {0}' },
  OffsiteLast:         { es: 'Última copia enviada: {0}',                en: 'Last copy sent: {0}',               fr: 'Dernière copie envoyée : {0}' },
  OffsiteLastAttempt:  { es: 'Último intento fallido: {0}',             en: 'Last failed attempt: {0}',          fr: 'Dernière tentative échouée : {0}' },
  OffsiteNoEmail:      { es: 'El email no está configurado en el servidor: no se pueden enviar copias.', en: 'Email is not configured on the server: copies cannot be sent.', fr: "L'e-mail n'est pas configuré sur le serveur : impossible d'envoyer les copies." },
  OffsiteSent:         { es: 'Copia enviada a {0}',                       en: 'Copy sent to {0}',                  fr: 'Copie envoyée à {0}' },
  SendBackupNow:       { es: 'Enviar copia ahora',                        en: 'Send copy now',                     fr: 'Envoyer maintenant' },
  UploadBackup:        { es: 'Subir copia',                               en: 'Upload copy',                       fr: 'Importer une copie' },
  UploadEmptyFile:     { es: 'El archivo está vacío (¿no se ha descargado de iCloud?)', en: 'The file is empty (not downloaded from iCloud?)', fr: "Le fichier est vide (pas téléchargé depuis iCloud ?)" },
  CreatingBackup:      { es: 'Creando backup...',                        en: 'Creating backup...',                fr: 'Création...' },
  BackupCreated:       { es: 'Backup creado',                            en: 'Backup created',                    fr: 'Sauvegarde créée' },
  RestoreBackup:       { es: 'Restaurar',                                en: 'Restore',                           fr: 'Restaurer' },
  Restoring:           { es: 'Restaurando...',                           en: 'Restoring...',                      fr: 'Restauration...' },
  BackupRestored:      { es: 'BD restaurada correctamente',              en: 'Database restored successfully',    fr: 'Base de données restaurée' },
  ConfirmRestore:      { es: '¿Restaurar la BD desde {0}? Se creará un backup previo automáticamente.', en: 'Restore DB from {0}? A pre-restore backup will be created automatically.', fr: 'Restaurer la BD depuis {0} ? Une sauvegarde préalable sera créée automatiquement.' },
  ConfirmRestoreDouble:{ es: '¿Estás seguro? Esta acción reemplazará toda la base de datos.', en: 'Are you sure? This will replace the entire database.', fr: 'Êtes-vous sûr ? Cela remplacera toute la base de données.' },
  NoBackups:           { es: 'No hay backups disponibles',               en: 'No backups available',              fr: 'Aucune sauvegarde disponible' },
  Download:            { es: 'Descargar',                                en: 'Download',                          fr: 'Télécharger' },

  // === AI Assistant ===
  TabAI:               { es: 'IA',                                       en: 'AI',                                fr: 'IA' },
  AIAssistant:         { es: 'Asistente IA',                             en: 'AI Assistant',                      fr: 'Assistant IA' },
  AIAnalysis:          { es: 'Análisis',                                 en: 'Analysis',                          fr: 'Analyse' },
  AIGenerate:          { es: 'Generar Rutina',                           en: 'Generate Routine',                  fr: 'Générer Routine' },
  AISuggest:           { es: 'Sugerencias',                              en: 'Suggestions',                       fr: 'Suggestions' },
  AIThinking:          { es: 'La IA está analizando...',                 en: 'AI is analyzing...',                fr: "L'IA analyse..." },
  AINoData:            { es: 'No hay datos suficientes',                 en: 'Not enough data',                   fr: 'Pas assez de données' },
  AIError:             { es: 'Error al consultar la IA',                 en: 'AI query error',                    fr: "Erreur de requête IA" },
  AISummary:           { es: 'Resumen',                                  en: 'Summary',                          fr: 'Résumé' },
  AIStrengths:         { es: 'Puntos Fuertes',                           en: 'Strengths',                        fr: 'Points Forts' },
  AIImprovements:      { es: 'Áreas de Mejora',                          en: 'Areas to Improve',                  fr: "Axes d'Amélioration" },
  AIPlateaus:          { es: 'Mesetas Detectadas',                       en: 'Plateaus Detected',                 fr: 'Plateaux Détectés' },
  AIRecommendations:   { es: 'Recomendaciones',                          en: 'Recommendations',                   fr: 'Recommandations' },
  AIConsistency:       { es: 'Consistencia Semanal',                     en: 'Weekly Consistency',                fr: 'Régularité Hebdomadaire' },
  AIMuscleBalance:     { es: 'Balance Muscular',                         en: 'Muscle Balance',                    fr: 'Équilibre Musculaire' },
  AIGenerateTitle:     { es: 'Generar Rutina con IA',                    en: 'AI Routine Generator',              fr: 'Générateur de Routine IA' },
  AIGoal:              { es: 'Objetivo',                                  en: 'Goal',                              fr: 'Objectif' },
  AIGoalHypertrophy:   { es: 'Hipertrofia',                              en: 'Hypertrophy',                       fr: 'Hypertrophie' },
  AIGoalStrength:      { es: 'Fuerza',                                   en: 'Strength',                          fr: 'Force' },
  AIGoalEndurance:     { es: 'Resistencia',                              en: 'Endurance',                         fr: 'Endurance' },
  AIGoalFatLoss:       { es: 'Pérdida de grasa',                         en: 'Fat Loss',                          fr: 'Perte de graisse' },
  AIGoalGeneral:       { es: 'Fitness general',                          en: 'General Fitness',                   fr: 'Fitness général' },
  AILevel:             { es: 'Nivel',                                     en: 'Level',                             fr: 'Niveau' },
  AILevelBeginner:     { es: 'Principiante',                              en: 'Beginner',                          fr: 'Débutant' },
  AILevelIntermediate: { es: 'Intermedio',                                en: 'Intermediate',                      fr: 'Intermédiaire' },
  AILevelAdvanced:     { es: 'Avanzado',                                  en: 'Advanced',                          fr: 'Avancé' },
  AIDays:              { es: 'Días por semana',                           en: 'Days per week',                     fr: 'Jours par semaine' },
  AIEquipment:         { es: 'Equipamiento',                              en: 'Equipment',                         fr: 'Équipement' },
  AIEquipmentPlaceholder: { es: 'Ej: Gimnasio completo, solo mancuernas...', en: 'E.g.: Full gym, dumbbells only...', fr: 'Ex: Salle complète, haltères uniquement...' },
  AINotes:             { es: 'Notas adicionales',                         en: 'Additional notes',                  fr: 'Notes supplémentaires' },
  AINotesPlaceholder:  { es: 'Ej: Lesión de hombro, preferencia por...', en: 'E.g.: Shoulder injury, prefer...',  fr: 'Ex: Blessure épaule, préférence...' },
  AIGenerateBtn:       { es: 'Generar Rutina',                            en: 'Generate Routine',                  fr: 'Générer Routine' },
  AISuggestTitle:      { es: 'Búsqueda Inteligente',                     en: 'Smart Search',                     fr: 'Recherche Intelligente' },
  AISuggestLabel:      { es: 'Pregunta sobre ejercicios',                en: 'Ask about exercises',               fr: 'Demander sur les exercices' },
  AISuggestPlaceholder:{ es: 'Ej: alternativas a press banca, ejercicios para espalda baja...', en: 'E.g.: bench press alternatives, lower back exercises...', fr: 'Ex: alternatives au développé couché...' },
  AISuggestBtn:        { es: 'Buscar',                                    en: 'Search',                            fr: 'Rechercher' },
  AISuggestions:       { es: 'Sugerencias',                               en: 'Suggestions',                       fr: 'Suggestions' },

  // === Tutorial / User Guide ===
  UserGuide:           { es: 'Guía de uso',                              en: 'User Guide',                        fr: "Guide d'utilisation" },
  TutorialTitle:       { es: 'Guía de uso de FitCycle',                  en: 'FitCycle User Guide',               fr: "Guide d'utilisation FitCycle" },
  TutorialSubtitle:    { es: 'Aprende a sacar el máximo partido a la app', en: 'Learn how to get the most out of the app', fr: "Apprenez à tirer le meilleur parti de l'app" },
  TutStep:             { es: 'Paso',                                     en: 'Step',                              fr: 'Étape' },
  BackToHome:          { es: 'Volver al inicio',                         en: 'Back to Home',                      fr: "Retour à l'accueil" },
  TutTOC:              { es: 'Índice',                                   en: 'Contents',                          fr: 'Sommaire' },

  // Welcome
  TutWelcomeTitle:     { es: 'Bienvenido a FitCycle',                    en: 'Welcome to FitCycle',               fr: 'Bienvenue sur FitCycle' },
  TutWelcomeDesc:      { es: 'FitCycle es tu compañero de entrenamiento personal. Organiza tu rutina semanal, registra cada serie con peso y repeticiones, y sigue tu progreso con estadísticas detalladas.', en: 'FitCycle is your personal workout companion. Organize your weekly routine, log every set with weight and reps, and track your progress with detailed stats.', fr: "FitCycle est votre compagnon d'entraînement personnel. Organisez votre routine hebdomadaire, enregistrez chaque série et suivez vos progrès." },
  TutWelcomeMockup:    { es: 'Tu entrenamiento, tu ritmo',               en: 'Your workout, your rhythm',         fr: 'Votre entraînement, votre rythme' },
  TutFeatureRoutines:  { es: 'Rutinas semanales',                        en: 'Weekly routines',                   fr: 'Routines hebdomadaires' },
  TutFeatureWorkouts:  { es: 'Tracking de series',                       en: 'Set tracking',                      fr: 'Suivi des séries' },
  TutFeatureStats:     { es: 'Estadísticas',                             en: 'Statistics',                        fr: 'Statistiques' },
  TutFeatureMeasurements: { es: 'Medidas corporales',                    en: 'Body measurements',                 fr: 'Mensurations' },
  TutFeatureMultilang: { es: '3 idiomas',                                en: '3 languages',                       fr: '3 langues' },
  TutFeatureOffline:   { es: 'Modo offline',                             en: 'Offline mode',                      fr: 'Mode hors ligne' },

  // Register
  TutRegisterTitle:    { es: 'Registro y activación',                    en: 'Registration & activation',         fr: "Inscription et activation" },
  TutRegisterDesc:     { es: 'Crea tu cuenta con usuario, email y contraseña. Recibirás un email para activar tu cuenta. Haz clic en el enlace y ya podrás iniciar sesión.', en: 'Create your account with username, email and password. You will receive an activation email. Click the link and you can sign in.', fr: "Créez votre compte avec nom d'utilisateur, email et mot de passe. Vous recevrez un email d'activation." },
  TutRegisterTip:      { es: 'La contraseña debe tener al menos 8 caracteres, mayúscula, minúscula, número y carácter especial.', en: 'Password must have at least 8 characters, uppercase, lowercase, number and special character.', fr: 'Le mot de passe doit contenir au moins 8 caractères, majuscule, minuscule, chiffre et caractère spécial.' },
  TutActivationFlow:   { es: 'Haz clic en el enlace del email para activar tu cuenta. Si no lo recibes, usa el botón "Reenviar".', en: 'Click the email link to activate. If you don\'t receive it, use the "Resend" button.', fr: 'Cliquez sur le lien pour activer. Si vous ne le recevez pas, utilisez le bouton "Renvoyer".' },

  // Home
  TutHomeTitle:        { es: 'Pantalla de inicio',                       en: 'Home Screen',                       fr: "Écran d'accueil" },
  TutHomeDesc:         { es: 'La tarjeta «Hoy» te muestra lo que toca entrenar hoy (grupos, ejercicios y series) y lo empiezas con un solo toque. Si es día de descanso, te dice cuál es el próximo entrenamiento, y si ya entrenaste hoy lo marca como hecho. Debajo tienes tus stats rápidos (entrenamientos, racha y último entrenamiento) y accesos a rutinas, estadísticas, calendario y esta guía.', en: 'The "Today" card shows what to train today (muscle groups, exercises and sets) and starts it with one tap. On a rest day it shows your next workout, and once you have trained it is marked as done. Below are quick stats (workouts, streak, last workout) and shortcuts to routines, stats, calendar and this guide.', fr: "La carte « Aujourd'hui » montre la séance du jour (groupes, exercices et séries) et la lance en un seul geste. Un jour de repos, elle indique la prochaine séance, et elle se marque comme faite une fois l'entraînement terminé. En dessous : stats rapides et accès aux routines, statistiques, calendrier et à ce guide." },

  // Routines
  TutRoutinesTitle:    { es: 'Crea tu rutina semanal',                   en: 'Create your weekly routine',        fr: 'Créez votre routine hebdomadaire' },
  TutRoutinesDesc:     { es: 'Organiza tu semana asignando grupos musculares a cada día. Configura los 7 días y deja los días de descanso vacíos. Toca cualquier día para editarlo.', en: 'Organize your week by assigning muscle groups to each day. Configure all 7 days and leave rest days empty. Tap any day to edit.', fr: "Organisez votre semaine en assignant des groupes musculaires. Configurez les 7 jours, laissez les jours de repos vides." },
  TutRoutinesTip:      { es: 'Puedes añadir varios grupos musculares al mismo día para entrenamientos combinados.', en: 'You can add multiple muscle groups to the same day for combined workouts.', fr: "Vous pouvez ajouter plusieurs groupes musculaires au même jour." },
  TutRoutinesTip2:     { es: 'Los días sin grupos musculares se muestran como días de descanso.', en: 'Days without muscle groups show as rest days.', fr: 'Les jours sans groupes musculaires sont des jours de repos.' },
  TutRestDay:          { es: 'Día de descanso',                          en: 'Rest day',                          fr: 'Jour de repos' },
  TutChest:            { es: 'Pecho',     en: 'Chest',    fr: 'Poitrine' },
  TutTriceps:          { es: 'Tríceps',   en: 'Triceps',  fr: 'Triceps' },
  TutBack:             { es: 'Espalda',   en: 'Back',     fr: 'Dos' },
  TutBiceps:           { es: 'Bíceps',    en: 'Biceps',   fr: 'Biceps' },
  TutLegs:             { es: 'Piernas',   en: 'Legs',     fr: 'Jambes' },
  TutGlutes:           { es: 'Glúteos',   en: 'Glutes',   fr: 'Fessiers' },

  // Exercises
  TutExercisesTitle:   { es: 'Configura tus ejercicios',                 en: 'Configure your exercises',          fr: 'Configurez vos exercices' },
  TutExercisesDesc:    { es: 'Para cada ejercicio configura series individuales con repeticiones y peso. Añade opciones avanzadas: tempo (velocidad de ejecución), tipo de agarre, agrupación en supersets y notas. También puedes crear ejercicios personalizados.', en: 'For each exercise set individual sets with reps and weight. Add advanced options: tempo (execution speed), grip type, superset grouping and notes. You can also create custom exercises.', fr: "Pour chaque exercice, configurez des séries individuelles. Options avancées : tempo, type de prise, supersets et notes. Créez aussi des exercices personnalisés." },
  TutExercisesTip:     { es: 'Cada serie puede tener su propio peso y repeticiones. Ideal para pirámides o drop sets.', en: 'Each set can have its own weight and reps. Ideal for pyramids or drop sets.', fr: 'Chaque série peut avoir son propre poids. Idéal pour les pyramides ou drop sets.' },
  TutExercisesTip2:    { es: 'El tempo define la velocidad: excéntrica (bajar) y concéntrica (subir). Ej: 3↓ 1⏸ 2↑', en: 'Tempo defines speed: eccentric (lower) and concentric (lift). E.g. 3↓ 1⏸ 2↑', fr: 'Le tempo définit la vitesse : excentrique (descendre) et concentrique (monter).' },
  TutExercisesTip3:    { es: 'Usa supersets para agrupar dos ejercicios que se alternan sin descanso entre ellos.', en: 'Use supersets to pair two exercises that alternate with no rest between them.', fr: 'Utilisez les supersets pour alterner deux exercices sans repos entre eux.' },
  TutExercisesTip4:    { es: 'El tempo y agarre se configuran por serie individual. Al importar un PDF, se extraen automáticamente.', en: 'Tempo and grip are configured per individual set. When importing a PDF, they are extracted automatically.', fr: 'Le tempo et la prise sont configurés par série. Lors de l\'import PDF, ils sont extraits automatiquement.' },
  TutTempoExplain:     { es: 'Velocidad de cada fase del movimiento', en: 'Speed of each movement phase', fr: 'Vitesse de chaque phase du mouvement' },
  TutGripExplain:      { es: 'Tipo de agarre para el ejercicio', en: 'Grip type for the exercise', fr: "Type de prise pour l'exercice" },
  TutGrip:             { es: 'Agarre',    en: 'Grip',     fr: 'Prise' },
  TutGripProne:        { es: 'Prono',     en: 'Prone',    fr: 'Pronation' },
  TutExampleNote:      { es: 'Mantener codos pegados al cuerpo', en: 'Keep elbows close to body', fr: 'Garder les coudes près du corps' },

  // Workout
  TutWorkoutTitle:     { es: 'Entrena',                                  en: 'Work Out',                          fr: 'Entraînez-vous' },
  TutWorkoutDesc:      { es: 'Inicia el entrenamiento del día y registra cada serie en tiempo real. Ajusta repeticiones y peso, ve el tempo y agarre configurados, y usa el temporizador de descanso con alerta sonora.', en: 'Start your daily workout and log each set in real time. Adjust reps and weight, see configured tempo and grip, and use the rest timer with audio alert.', fr: "Commencez l'entraînement du jour. Ajustez répétitions et poids, voyez le tempo et la prise, utilisez le minuteur avec alerte sonore." },
  TutCurrentExercise:  { es: 'Ejercicio',                                en: 'Exercise',                          fr: 'Exercice' },
  TutLogSet:           { es: 'Registrar serie',                          en: 'Log set',                           fr: 'Enregistrer série' },
  TutRestTimer:        { es: 'Descanso',                                 en: 'Rest',                              fr: 'Repos' },
  TutWorkoutTip:       { es: 'Los pesos se cargan automáticamente del último entrenamiento completado para ese día. Bajo el peso verás la sugerencia de progresión: si la última vez completaste las reps marcadas te propone subir peso; si no, repetirlo. Tócala para aplicarla a la serie.', en: 'Weights auto-load from your last completed workout for that day. Below the weight you get the progression hint: completed the target reps last time → it suggests adding weight; otherwise repeating it. Tap it to apply to the set.', fr: "Les poids se chargent automatiquement du dernier entraînement complété. Sous le poids, l'indice de progression : répétitions atteintes la dernière fois → plus de poids ; sinon répéter. Touchez pour appliquer." },
  TutWorkoutTip2:      { es: 'Usa la lista de ejercicios (arriba) para saltar directamente a cualquier ejercicio.', en: 'Use the exercise list (top) to jump directly to any exercise.', fr: "Utilisez la liste d'exercices pour sauter directement à un exercice." },
  TutWorkoutTip3:      { es: 'En supersets, la app alterna automáticamente entre los ejercicios emparejados.', en: 'In supersets, the app automatically alternates between paired exercises.', fr: "En supersets, l'app alterne automatiquement entre les exercices." },
  TutWorkoutTip4:      { es: 'Al completar una serie, la parte ⏱ del botón lanza el descanso a pantalla completa: una cuenta atrás circular que pita al llegar a 0 y desbloquea la siguiente serie, mostrando debajo qué toca después (ejercicio, serie y reps × peso). La parte derecha ⏭ pasa a la siguiente serie SIN descanso, y dentro del pop-up el botón «Saltar el descanso» lo cierra cuando quieras. Ajusta la duración con el selector del cronómetro.', en: 'After each set, the ⏱ part of the button launches the full-screen rest: a circular countdown that beeps at 0 and unlocks the next set, showing below what comes next (exercise, set and reps × weight). The right ⏭ part advances WITHOUT rest, and the Skip-the-rest button inside the pop-up closes it whenever you want. Adjust the duration with the timer picker.', fr: "Après chaque série, la partie ⏱ du bouton lance le repos plein écran : compte à rebours circulaire qui sonne à 0 et débloque la série suivante, avec en dessous ce qui arrive (exercice, série, reps × poids). La partie droite ⏭ avance SANS repos, et le bouton « Passer le repos » ferme le pop-up quand tu veux. Réglez la durée avec le sélecteur du chrono." },
  TutWorkoutTip5:      { es: 'Se muestra tu 1RM estimado (Epley) y se celebra cada PR con animación.', en: 'Your estimated 1RM (Epley) is shown and each PR is celebrated with an animation.', fr: 'Votre 1RM estimé (Epley) est affiché et chaque PR célébré.' },
  TutWorkoutTip6:      { es: 'Durante el entrenamiento la pantalla no se apaga sola, para que el descanso y el pitido no se pierdan. Por seguridad, si dejas el móvil 3 minutos sin tocarlo (y sin descanso en marcha), la app vuelve a permitir el bloqueo automático del iPhone: así nadie se encuentra tu teléfono desbloqueado. Al tocar la pantalla, se reactiva.', en: 'During the workout the screen stays awake so the rest countdown and its beep are never missed. For safety, if the phone sits untouched for 3 minutes (with no rest running), the app lets the iPhone auto-lock again so no one finds it unlocked. Touching the screen re-arms it.', fr: "Pendant l'entraînement, l'écran reste allumé pour ne pas manquer le repos ni le bip. Par sécurité, après 3 minutes sans toucher le téléphone (sans repos en cours), l'appli laisse l'iPhone se verrouiller à nouveau. Un toucher le réactive." },
  TutWorkoutTip7:      { es: 'Toca 📊 para ver tus últimas sesiones de ese ejercicio serie a serie, y ▶ junto al tempo para activar el metrónomo que marca el ritmo con pitidos. En Editar día puedes hacer que un ejercicio alterne con otro cada 2 semanas, cada uno con su historial de pesos.', en: 'Tap 📊 to see your last sessions of that exercise set by set, and ▶ next to the tempo for a metronome that beeps the rhythm. In Edit Day an exercise can alternate with another every 2 weeks, each keeping its own weight history.', fr: "Touchez 📊 pour voir vos dernières séances de l'exercice série par série, et ▶ près du tempo pour le métronome. Dans Modifier le jour, un exercice peut alterner avec un autre toutes les 2 semaines." },
  TutWorkoutTip8:      { es: '🏆 Si levantas más peso que nunca en un ejercicio, la app lo celebra en el momento. Al finalizar verás el volumen total movido y la comparación con tu sesión anterior de ese día.', en: '🏆 Lift more than ever on an exercise and the app celebrates it on the spot. At the end you get total volume moved and a comparison with your previous session of that day.', fr: "🏆 Soulevez plus que jamais et l'appli le célèbre sur-le-champ. À la fin : volume total et comparaison avec votre séance précédente." },
  TutWorkoutTip9:      { es: '🏋️ Toca el botón de discos junto al peso y te dice qué discos poner por cada lado de la barra. Puedes configurar el peso de la barra y los discos que hay en tu gimnasio.', en: '🏋️ Tap the plates button next to the weight and it tells you which plates to load per side of the bar. You can configure the bar weight and the plates available at your gym.', fr: "🏋️ Touchez le bouton disques près du poids : il indique quels disques charger de chaque côté de la barre. Configurez la barre et les disques de ta salle." },
  TutWorkoutTip10:     { es: '📝 Con "Mi nota" guardas apuntes personales por ejercicio (ajustes de máquina, molestias, trucos) y te aparecen cada vez que vuelves a ese ejercicio. Son independientes de las notas del entrenador.', en: '📝 With "My note" you keep personal notes per exercise (machine settings, aches, cues) and they show up every time you return to that exercise. Independent from the trainer\'s notes.', fr: "📝 Avec « Ma note », gardez des notes personnelles par exercice (réglages, gênes, astuces) ; elles réapparaissent à chaque fois. Indépendantes des notes du coach." },
  TutWorkoutTip11:     { es: '⌚ Apple Watch: en Cuenta › Apple Watch genera tus enlaces y crea un atajo en la app Atajos para cada acción (serie hecha, descanso, anterior, ±2,5 kg, qué toca). «Serie hecha» y «Descanso» ponen en marcha el temporizador del propio reloj con el descanso exacto. Desde el reloj avanzas series aunque el iPhone esté bloqueado; la app se pone al día al desbloquearlo.', en: '⌚ Apple Watch: in Account › Apple Watch generate your links and create a shortcut in the Shortcuts app for each action (set done, rest, previous, ±2.5 kg, what\'s next). "Set done" and "Rest" start the watch\'s own timer with the exact rest. From the watch you move through sets even with the iPhone locked; the app catches up when you unlock it.', fr: "⌚ Apple Watch : dans Compte › Apple Watch génère tes liens et crée un raccourci dans l'app Raccourcis pour chaque action (série faite, repos, précédente, ±2,5 kg, la suite). « Série faite » et « Repos » lancent le minuteur de la montre avec le repos exact. Depuis la montre tu avances même iPhone verrouillé ; l'app se met à jour au déverrouillage." },
  TutWorkoutTip12: { es: 'Si cierras la app, el iPhone la cierra en segundo plano o tienes que volver a iniciar sesión, al abrirla de nuevo vuelves al mismo ejercicio, serie, pesos y descanso donde lo dejaste (hasta 4 h sin tocarla). Desde Inicio puedes continuarlo o descartarlo.', en: 'If you close the app, iOS kills it in the background or you have to sign in again, reopening it takes you back to the same exercise, set, weights and rest where you left off (up to 4 h idle). From Home you can resume or discard it.', fr: "Si vous fermez l'app, si iOS la ferme en arrière-plan ou si vous devez vous reconnecter, en la rouvrant vous retrouvez le même exercice, série, poids et repos (jusqu'à 4 h d'inactivité). Depuis l'accueil vous pouvez reprendre ou abandonner." },
  TutWorkoutTip13: { es: '🔥 Antes de la primera serie de cada ejercicio (desde 20 kg) aparecen las series de calentamiento: de 1 a 3 series de aproximación (por ejemplo 40 % × 8, 60 % × 5 y 80 % × 3 del peso de trabajo), redondeadas a 2,5 kg. Tócalas para marcarlas como hechas; no cuentan como series del entrenamiento. Se abren solas en el primer ejercicio de cada grupo muscular y puedes desactivarlas en Cuenta.', en: '🔥 Before the first set of each exercise (from 20 kg) you get warm-up sets: 1 to 3 ramp-up sets (e.g. 40% × 8, 60% × 5 and 80% × 3 of your working weight), rounded to 2.5 kg. Tap them to tick them off; they do not count as workout sets. They open on the first exercise of each muscle group and can be turned off in Account.', fr: '🔥 Avant la première série de chaque exercice (dès 20 kg), des séries d\'échauffement apparaissent : 1 à 3 séries d\'approche (par ex. 40 % × 8, 60 % × 5 et 80 % × 3 de la charge de travail), arrondies à 2,5 kg. Touchez-les pour les cocher ; elles ne comptent pas comme séries. Elles s\'ouvrent sur le premier exercice de chaque groupe musculaire et se désactivent dans Compte.' },
  TutWorkoutTip14: { es: '💯 Esfuerzo (RIR): al terminar cada serie, toca cuántas repeticiones te quedaban en reserva: 0 = al fallo, 1, 2, 3 o 4+. Es opcional y se guarda con la serie (lo verás en el historial y el resumen). La próxima vez afina la sugerencia de peso: con RIR 0 te propone repetir, con 1-2 subir un salto y con 3 o más subir dos.', en: '💯 Effort (RIR): after each set, tap how many reps you had left: 0 = to failure, 1, 2, 3 or 4+. It is optional and saved with the set (shown in history and summary). Next time it fine-tunes the weight hint: RIR 0 suggests repeating, 1-2 one step up and 3+ two steps up.', fr: '💯 Effort (RIR) : après chaque série, touchez combien de répétitions il vous restait : 0 = à l\'échec, 1, 2, 3 ou 4+. Facultatif, il est enregistré avec la série (historique et résumé). La fois suivante, il affine la suggestion de charge : RIR 0 propose de répéter, 1-2 un palier de plus et 3+ deux paliers.' },

  // Summary
  TutSummaryTitle:     { es: 'Resumen del entrenamiento',                en: 'Workout Summary',                   fr: "Résumé de l'entraînement" },
  TutSummaryDesc:      { es: 'Al terminar, ve un resumen completo con duración, ejercicios, series y récords personales. Incluye un desglose detallado por ejercicio mostrando cada serie con su peso.', en: 'After finishing, see a full summary: duration, exercises, sets and personal records. Includes a detailed per-exercise breakdown showing each set with weight.', fr: "Résumé complet : durée, exercices, séries et records personnels. Détail par exercice avec chaque série." },
  TutWorkoutComplete:  { es: '¡Entrenamiento completado!',               en: 'Workout Complete!',                 fr: 'Entraînement terminé !' },
  TutExerciseBreakdown:{ es: 'Desglose por ejercicio',                   en: 'Exercise breakdown',                fr: 'Détail par exercice' },

  // Stats
  TutStatsTitle:       { es: 'Estadísticas y progreso',                  en: 'Statistics & Progress',             fr: 'Statistiques et progrès' },
  TutStatsDesc:        { es: 'Consulta tus estadísticas: entrenamientos, series, repeticiones y racha. Gráficos de actividad semanal, ejercicios más frecuentes y progresión de peso por ejercicio. Historial completo con detalle expandible por serie.', en: 'View your stats: workouts, sets, reps and streak. Weekly activity charts, most frequent exercises and weight progression per exercise. Full history with expandable set details.', fr: "Stats globales, graphiques d'activité hebdomadaire, exercices fréquents et progression de poids. Historique complet avec détails par série." },
  TutWeeklyChart:      { es: 'Actividad semanal',                        en: 'Weekly activity',                   fr: 'Activité hebdomadaire' },
  TutTopExercises:     { es: 'Ejercicios más frecuentes',                en: 'Most frequent exercises',           fr: 'Exercices les plus fréquents' },
  TutWeightProgression:{ es: 'Progresión de peso (toca un ejercicio)',    en: 'Weight progression (tap an exercise)', fr: 'Progression de poids (appuyez sur un exercice)' },
  TutStatsTip:         { es: 'Toca un ejercicio para ver tu progresión de peso a lo largo del tiempo.',  en: 'Tap an exercise to see your weight progression over time.', fr: "Appuyez sur un exercice pour voir votre progression de poids." },
  TutStatsTip2:        { es: 'El historial muestra tus últimos 10 entrenamientos. Toca uno para ver el detalle serie a serie.', en: 'History shows your last 10 workouts. Tap one to see set-by-set details.', fr: "L'historique montre vos 10 derniers entraînements. Appuyez pour voir le détail." },
  TutStatsTip3:        { es: '📊 Volumen semanal: cuántas series has hecho de cada grupo muscular de lunes a domingo, con la franja orientativa de 10–20 series por semana (naranja por debajo, verde dentro, morado por encima). También salen los grupos de tu rutina que aún no has entrenado. Las flechas comparan con la semana pasada a estas alturas, y con ‹ › ves semanas anteriores.', en: '📊 Weekly volume: how many sets you did for each muscle group Monday to Sunday, against the 10–20 sets/week reference band (orange below, green inside, purple above). Groups in your routine not trained yet also show up. Arrows compare with last week at this point; use ‹ › for earlier weeks.', fr: '📊 Volume hebdo : combien de séries par groupe musculaire du lundi au dimanche, avec la plage indicative de 10–20 séries/semaine (orange en dessous, vert dedans, violet au-dessus). Les groupes de votre routine pas encore travaillés apparaissent aussi. Les flèches comparent avec la semaine dernière au même moment ; ‹ › pour les semaines précédentes.' },
  Reps:                { es: 'Reps',                                     en: 'Reps',                              fr: 'Reps' },

  // Measurements
  TutMeasurementsTitle:{ es: 'Medidas corporales',                       en: 'Body Measurements',                 fr: 'Mensurations corporelles' },
  TutMeasurementsDesc: { es: 'Registra hasta 13 medidas diferentes: peso, altura, pecho, cintura, caderas, bíceps (L/R), muslos (L/R), gemelos (L/R), cuello y grasa corporal. Cálculo automático de IMC con categorías coloreadas y gráficas de tendencia.', en: 'Track up to 13 measurements: weight, height, chest, waist, hips, biceps (L/R), thighs (L/R), calves (L/R), neck and body fat. Auto BMI calculation with color-coded categories and trend charts.', fr: "Suivez jusqu'à 13 mensurations avec calcul IMC automatique, catégories colorées et graphiques de tendance." },
  TutMeasurementsTip:  { es: 'Añade medidas regularmente para ver tu evolución en las gráficas de tendencia.', en: 'Add measurements regularly to see your progress in trend charts.', fr: 'Ajoutez des mesures régulièrement pour voir votre évolution.' },
  TutMeasurementsTip3: { es: 'Fotos de progreso: debajo de las medidas puedes guardar fotos de frente, perfil y espalda y compararlas en «Comparar» (antes/después). Son privadas, se reducen y se les quita la ubicación. No van en la copia de seguridad por correo.', en: 'Progress photos: below your measurements you can save front, side and back photos and compare them with "Compare" (before/after). They are private, resized and stripped of location. They are not included in the email backup.', fr: "Photos de progression : sous vos mesures, enregistrez des photos de face, profil et dos et comparez-les avec « Comparer » (avant/après). Elles sont privées, réduites et sans localisation. Elles ne sont pas incluses dans la sauvegarde par e-mail." },
  TutMeasurementsTip2: { es: 'Los valores se pre-rellenan con tu última medición. Selecciona qué campos quieres trackear.', en: 'Values pre-fill from your last measurement. Select which fields to track.', fr: 'Les valeurs se pré-remplissent depuis votre dernière mesure.' },
  TutBMINormal:        { es: 'Peso normal (18.5-24.9)',                  en: 'Normal weight (18.5-24.9)',         fr: 'Poids normal (18.5-24.9)' },

  // Account
  TutAccountTitle:     { es: 'Cuenta y ajustes',                         en: 'Account & Settings',                fr: 'Compte et paramètres' },
  TutAccountDesc:      { es: 'Edita tu perfil (nombre, email), cambia tu contraseña, activa la autenticación en dos pasos (2FA), selecciona idioma y tema, y cierra sesión.', en: 'Edit your profile (name, email), change your password, enable two-factor authentication (2FA), select language and theme, and log out.', fr: "Modifiez votre profil, changez votre mot de passe, activez l'authentification à deux facteurs (2FA), sélectionnez la langue et le thème, et déconnectez-vous." },
  TutChangePassword:   { es: 'Cambiar contraseña',                       en: 'Change password',                   fr: 'Changer le mot de passe' },
  Tut2FADesc:          { es: 'Protege tu cuenta con código temporal',    en: 'Protect your account with a temporary code', fr: 'Protégez votre compte avec un code temporaire' },
  Tut2FAFlow:          { es: 'Añade una capa extra de seguridad. Al activar 2FA, cada vez que inicies sesión necesitarás un código de 6 dígitos generado por tu app authenticator (Google Authenticator, Authy, etc.).',
                         en: 'Add an extra layer of security. When 2FA is enabled, you will need a 6-digit code from your authenticator app (Google Authenticator, Authy, etc.) every time you log in.',
                         fr: 'Ajoutez une couche de sécurité supplémentaire. Avec le 2FA activé, vous aurez besoin d\'un code à 6 chiffres de votre application d\'authentification à chaque connexion.' },
  Tut2FAStep1:         { es: 'Escanear QR',       en: 'Scan QR',         fr: 'Scanner QR' },
  Tut2FAStep2:         { es: 'Verificar código',   en: 'Verify code',     fr: 'Vérifier code' },
  Tut2FAStep3:         { es: '2FA activado',        en: '2FA enabled',     fr: '2FA activé' },
  Tut2FATip:           { es: 'Al activar 2FA recibirás 8 códigos de recuperación. Guárdalos en un lugar seguro por si pierdes acceso a tu app.',
                         en: 'When enabling 2FA you will receive 8 recovery codes. Save them in a safe place in case you lose access to your app.',
                         fr: 'En activant le 2FA, vous recevrez 8 codes de récupération. Conservez-les en lieu sûr.' },
  Tut2FATip2:          { es: 'Para desactivar 2FA necesitarás introducir tu contraseña actual.',
                         en: 'To disable 2FA you will need to enter your current password.',
                         fr: 'Pour désactiver le 2FA, vous devrez entrer votre mot de passe actuel.' },

  // Offline / PWA
  TutOfflineTitle:     { es: 'Modo offline y PWA',                       en: 'Offline Mode & PWA',                fr: 'Mode hors ligne et PWA' },
  TutOfflineDesc:      { es: 'FitCycle funciona como app nativa en tu móvil. Instálala desde el navegador y úsala sin conexión. Incluye modo oscuro automático según la preferencia de tu dispositivo.', en: 'FitCycle works like a native app on your phone. Install it from the browser and use it offline. Includes automatic dark mode based on your device preference.', fr: "FitCycle fonctionne comme une app native. Installez-la depuis le navigateur et utilisez-la hors ligne. Mode sombre automatique selon les préférences de votre appareil." },
  TutPWA:              { es: 'Instalar como app',                        en: 'Install as app',                    fr: "Installer comme app" },
  TutOffline1:         { es: 'Funciona sin conexión a internet',         en: 'Works without internet connection',  fr: 'Fonctionne sans connexion internet' },
  TutOffline2:         { es: 'Se actualiza automáticamente cuando hay conexión', en: 'Auto-updates when connected', fr: 'Se met à jour automatiquement avec connexion' },
  TutOffline3:         { es: 'Instálala: menú del navegador → "Añadir a pantalla de inicio"', en: 'Install: browser menu → "Add to Home Screen"', fr: "Installer : menu du navigateur → \"Ajouter à l'écran d'accueil\"" },
  TutOffline4:         { es: 'Icono propio en tu pantalla, como una app nativa', en: 'Own icon on your screen, like a native app', fr: "Icône propre sur votre écran, comme une app native" },
  TutOfflineTip:       { es: 'Los datos se sincronizan automáticamente cuando vuelves a tener conexión.', en: 'Data syncs automatically when you reconnect.', fr: 'Les données se synchronisent automatiquement à la reconnexion.' },

  // AI Tutorial
  TutAITitle:          { es: 'Asistente IA',                              en: 'AI Assistant',                      fr: 'Assistant IA' },
  TutAIDesc:           { es: 'Usa inteligencia artificial para mejorar tus entrenamientos con análisis, generación de rutinas y sugerencias.', en: 'Use AI to improve your workouts with analysis, routine generation, and suggestions.', fr: "Utilisez l'IA pour améliorer vos entraînements avec analyse, génération de routines et suggestions." },
  TutAIAnalysis:       { es: 'Análisis de progreso',                      en: 'Progress Analysis',                 fr: 'Analyse de progression' },
  TutAIAnalysisDesc:   { es: 'La IA analiza tus últimas 8 semanas y detecta fortalezas, mesetas y áreas de mejora', en: 'AI analyzes your last 8 weeks and detects strengths, plateaus, and areas for improvement', fr: "L'IA analyse vos 8 dernières semaines et détecte forces, plateaux et axes d'amélioration" },
  TutAIGenerate:       { es: 'Generar rutina',                            en: 'Generate Routine',                  fr: 'Générer routine' },
  TutAIGenerateDesc:   { es: 'Crea una rutina semanal personalizada según tu objetivo, nivel y días disponibles', en: 'Create a personalized weekly routine based on your goal, level, and available days', fr: 'Créez une routine hebdomadaire personnalisée selon votre objectif, niveau et jours disponibles' },
  TutAISuggest:        { es: 'Sugerencias de ejercicios',                 en: 'Exercise Suggestions',              fr: "Suggestions d'exercices" },
  TutAISuggestDesc:    { es: 'Pregunta sobre alternativas, ejercicios para grupos específicos o cualquier duda', en: 'Ask about alternatives, exercises for specific muscle groups, or any question', fr: 'Demandez des alternatives, exercices pour groupes spécifiques ou toute question' },
  TutAITip:            { es: 'El asistente IA usa tu historial real para darte consejos personalizados. Cuantos más entrenamientos registres, mejores serán las recomendaciones.', en: 'The AI assistant uses your real history for personalized advice. The more workouts you log, the better the recommendations.', fr: "L'assistant IA utilise votre historique réel pour des conseils personnalisés. Plus vous enregistrez d'entraînements, meilleures sont les recommandations." },

  // Admin
  TutAdminTitle:       { es: 'Panel de administración',                  en: 'Admin Panel',                       fr: "Panneau d'administration" },
  TutAdminDesc:        { es: 'Herramientas avanzadas disponibles para administradores y superusuarios.', en: 'Advanced tools available for administrators and superusers.', fr: 'Outils avancés pour administrateurs et superutilisateurs.' },
  TutAdminFeatures:    { es: 'Funcionalidades de administrador',         en: 'Admin features',                    fr: "Fonctionnalités d'administration" },
  TutCopyRoutines:     { es: 'Copiar rutinas',                           en: 'Copy routines',                     fr: 'Copier des routines' },
  TutCopyRoutinesDesc: { es: 'Copia la rutina completa de un usuario a otro', en: 'Copy a user\'s full routine to another user', fr: "Copier la routine complète d'un utilisateur à un autre" },
  TutImportPDF:        { es: 'Importar rutina desde PDF',                en: 'Import routine from PDF',           fr: 'Importer une routine depuis PDF' },
  TutImportPDFDesc:    { es: 'Sube un PDF y se parsea automáticamente en ejercicios', en: 'Upload a PDF and it auto-parses into exercises', fr: "Téléchargez un PDF, il est automatiquement converti en exercices" },
  TutTemplates:        { es: 'Plantillas de rutina',                     en: 'Routine templates',                 fr: 'Modèles de routine' },
  TutTemplatesDesc:    { es: 'Guarda, visualiza y aplica rutinas como plantillas reutilizables', en: 'Save, view and apply routines as reusable templates', fr: 'Sauvegardez et appliquez des routines comme modèles réutilisables' },
  TutUserMgmt:         { es: 'Gestión de usuarios',                      en: 'User management',                   fr: 'Gestion des utilisateurs' },
  TutUserMgmtDesc:     { es: 'Crear, editar, activar/desactivar y asignar roles a usuarios', en: 'Create, edit, activate/deactivate and assign roles to users', fr: 'Créer, modifier, activer/désactiver et assigner des rôles' },
  TutSQLConsole:       { es: 'Consola SQL',                              en: 'SQL Console',                       fr: 'Console SQL' },
  TutSQLConsoleDesc:   { es: 'Ejecuta consultas SQL directamente sobre la base de datos', en: 'Run SQL queries directly on the database', fr: 'Exécutez des requêtes SQL directement sur la base de données' },
  TutBackups:          { es: 'Backups',                                  en: 'Backups',                           fr: 'Sauvegardes' },
  TutBackupsDesc:      { es: 'Crea, descarga y restaura backups de la base de datos', en: 'Create, download and restore database backups', fr: 'Créez, téléchargez et restaurez des sauvegardes' },
  TutDownloadDB:       { es: 'Descargar base de datos',                  en: 'Download database',                 fr: 'Télécharger la base de données' },
  TutDownloadDBDesc:   { es: 'Descarga el archivo SQLite completo',      en: 'Download the full SQLite file',     fr: 'Téléchargez le fichier SQLite complet' },
  TutImpersonate:      { es: 'Iniciar sesión como otro usuario',         en: 'Login as another user',             fr: "Se connecter en tant qu'autre utilisateur" },
  TutImpersonateDesc:  { es: 'Accede a la cuenta de otro usuario para soporte', en: 'Access another user\'s account for support', fr: "Accédez au compte d'un autre utilisateur pour le support" },

  // === Cardio & Abs ===
  Cardio:              { es: 'Cardio',                                    en: 'Cardio',                            fr: 'Cardio' },
  CardioType:          { es: 'Tipo de cardio',                            en: 'Cardio type',                       fr: 'Type de cardio' },
  CardioMinutes:       { es: 'Minutos de cardio',                         en: 'Cardio minutes',                    fr: 'Minutes de cardio' },
  Abs:                 { es: 'Abdominales',                               en: 'Abs',                               fr: 'Abdominaux' },
  AbsExercise:         { es: 'Ejercicio de abdominales',                  en: 'Abs exercise',                      fr: 'Exercice abdominaux' },
  AbsSets:             { es: 'Series de abdominales',                     en: 'Abs sets',                          fr: 'Séries abdominaux' },
  AbsReps:             { es: 'Repeticiones de abdominales',               en: 'Abs reps',                          fr: 'Répétitions abdominaux' },
  Treadmill:           { es: 'Cinta',                                     en: 'Treadmill',                         fr: 'Tapis roulant' },
  Bike:                { es: 'Bicicleta',                                 en: 'Bike',                              fr: 'Vélo' },
  Elliptical:          { es: 'Elíptica',                                  en: 'Elliptical',                        fr: 'Elliptique' },
  Rowing:              { es: 'Remo',                                      en: 'Rowing',                            fr: 'Rameur' },
  Stairmaster:         { es: 'Escaladora',                                en: 'Stairmaster',                       fr: 'Escalier' },
  Crunch:              { es: 'Crunch',                                    en: 'Crunch',                            fr: 'Crunch' },
  Plank:               { es: 'Plancha',                                   en: 'Plank',                             fr: 'Planche' },
  LegRaise:            { es: 'Elevación piernas',                         en: 'Leg Raise',                         fr: 'Relevé de jambes' },
  RussianTwist:        { es: 'Russian twist',                             en: 'Russian Twist',                     fr: 'Russian Twist' },
  AbWheel:             { es: 'Ab Wheel',                                  en: 'Ab Wheel',                          fr: 'Ab Wheel' },
  Other:               { es: 'Otro',                                      en: 'Other',                             fr: 'Autre' },
  MinUnit:             { es: 'min',                                       en: 'min',                               fr: 'min' },

  // === Utils / Modals ===
  OK:                  { es: 'Aceptar',                                   en: 'OK',                                fr: 'OK' },
  WorkoutSaveError:    { es: 'Error al guardar, tu progreso se mantiene',  en: 'Save failed, your progress is kept', fr: 'Erreur de sauvegarde, votre progression est conservée' },
  ThisWeek:            { es: 'Esta semana',                                en: 'This week',                         fr: 'Cette semaine' },
  WeeksAgo:            { es: 'Hace {0} sem.',                              en: '{0} weeks ago',                      fr: 'Il y a {0} sem.' },
  CurrentPassword:     { es: 'Contraseña actual',                          en: 'Current password',                   fr: 'Mot de passe actuel' },
  NewPassword:         { es: 'Nueva contraseña',                           en: 'New password',                       fr: 'Nouveau mot de passe' },
  PasswordChanged:     { es: 'Contraseña cambiada correctamente',          en: 'Password changed successfully',      fr: 'Mot de passe changé avec succès' },

  // === Exercise reorder ===
  MoveUp:              { es: 'Subir',                                     en: 'Move up',                            fr: 'Monter' },
  MoveDown:            { es: 'Bajar',                                     en: 'Move down',                          fr: 'Descendre' },

  // === Apple Watch (Shortcuts remote control) ===
  WatchTitle:            { es: 'Apple Watch',                      en: 'Apple Watch',                    fr: 'Apple Watch' },
  WatchIntro:            { es: 'Controla el entreno desde el reloj con la app Atajos: marca series, ajusta el peso y consulta qué toca, aunque el iPhone esté bloqueado.',
                           en: 'Control your workout from the watch with the Shortcuts app: log sets, adjust the weight and check what\'s next, even with the iPhone locked.',
                           fr: 'Contrôle ta séance depuis la montre avec l\'app Raccourcis : valide les séries, ajuste le poids et vois la suite, même iPhone verrouillé.' },
  WatchConnect:          { es: 'Conectar Apple Watch',             en: 'Connect Apple Watch',            fr: 'Connecter l\'Apple Watch' },
  WatchConnected:        { es: '⌚ Conectado',                     en: '⌚ Connected',                   fr: '⌚ Connectée' },
  WatchLastUsed:         { es: 'Último uso: {0}',                  en: 'Last used: {0}',                 fr: 'Dernière utilisation : {0}' },
  WatchNeverUsed:        { es: 'Aún no se ha usado desde el reloj', en: 'Not used from the watch yet',   fr: 'Pas encore utilisée depuis la montre' },
  WatchRegenerate:       { es: 'Generar enlaces nuevos',           en: 'Generate new links',             fr: 'Générer de nouveaux liens' },
  WatchRegenerateConfirm:{ es: 'Los enlaces actuales dejarán de funcionar y tendrás que actualizar tus atajos. ¿Continuar?',
                           en: 'Your current links will stop working and you\'ll need to update your shortcuts. Continue?',
                           fr: 'Les liens actuels cesseront de fonctionner et tu devras mettre à jour tes raccourcis. Continuer ?' },
  WatchDisconnect:       { es: 'Desconectar',                      en: 'Disconnect',                     fr: 'Déconnecter' },
  WatchDisconnectConfirm:{ es: '¿Desconectar el Apple Watch? Tus atajos dejarán de funcionar.',
                           en: 'Disconnect the Apple Watch? Your shortcuts will stop working.',
                           fr: 'Déconnecter l\'Apple Watch ? Tes raccourcis cesseront de fonctionner.' },
  WatchLinksTitle:       { es: 'Tus enlaces para el Apple Watch',  en: 'Your Apple Watch links',         fr: 'Tes liens pour l\'Apple Watch' },
  WatchLinksOnce:        { es: 'Guárdalos ahora: por seguridad no se vuelven a mostrar. Si los pierdes, genera unos nuevos.',
                           en: 'Save them now: for security they won\'t be shown again. If you lose them, generate new ones.',
                           fr: 'Garde-les maintenant : par sécurité ils ne seront plus affichés. Si tu les perds, génères-en de nouveaux.' },
  WatchActNext:          { es: 'Serie hecha (con descanso)',       en: 'Set done (with rest)',           fr: 'Série faite (avec repos)' },
  WatchActSkip:          { es: 'Siguiente sin descanso',           en: 'Next without rest',              fr: 'Suivant sans repos' },
  WatchActPrev:          { es: 'Serie anterior',                   en: 'Previous set',                   fr: 'Série précédente' },
  WatchActPlus:          { es: 'Subir 2,5 kg',                     en: 'Add 2.5 kg',                     fr: 'Ajouter 2,5 kg' },
  WatchActMinus:         { es: 'Bajar 2,5 kg',                     en: 'Remove 2.5 kg',                  fr: 'Retirer 2,5 kg' },
  WatchActStatus:        { es: '¿Qué toca?',                       en: 'What\'s next?',                  fr: 'C\'est quoi la suite ?' },
  WatchActRest:          { es: 'Descanso (sin avanzar)',           en: 'Rest (without advancing)',       fr: 'Repos (sans avancer)' },
  WatchTimerGroup:       { es: '⏱ Con temporizador en el reloj',  en: '⏱ With a timer on the watch',   fr: '⏱ Avec minuteur sur la montre' },
  WatchTimerIntro:       { es: 'Estos atajos ponen en marcha el temporizador del propio Apple Watch con el descanso exacto: cuenta atrás en la muñeca, vibración al acabar y pausa/cancelar desde el reloj. Si pulsas Siguiente en el iPhone, «¿Qué toca?» recoge el descanso que queda.',
                           en: 'These shortcuts start the Apple Watch\'s own timer with the exact rest: countdown on your wrist, a buzz when it ends, pause/cancel from the watch. If you tap Next on the iPhone, "What\'s next?" picks up the remaining rest.',
                           fr: 'Ces raccourcis lancent le minuteur de l\'Apple Watch avec le repos exact : compte à rebours au poignet, vibration à la fin, pause/annuler depuis la montre. Si tu appuies sur Suivant sur l\'iPhone, « C\'est quoi la suite ? » reprend le repos restant.' },
  WatchTimerStep2:       { es: 'Añade «Obtener valor del diccionario» con la clave rest.',
                           en: 'Add "Get Dictionary Value" with the key rest.',
                           fr: 'Ajoute « Obtenir la valeur du dictionnaire » avec la clé rest.' },
  WatchTimerStep3:       { es: 'Añade «Si» (Valor del diccionario es mayor que 0) y dentro «Iniciar temporizador» con ese valor en segundos.',
                           en: 'Add "If" (Dictionary Value is greater than 0) and inside it "Start Timer" with that value in seconds.',
                           fr: 'Ajoute « Si » (valeur du dictionnaire supérieure à 0) et dedans « Démarrer le minuteur » avec cette valeur en secondes.' },
  WatchTimerStep4:       { es: 'Tras «Fin si», añade «Obtener valor del diccionario» con la clave text (del Contenido de URL) y «Mostrar resultado».',
                           en: 'After "End If", add "Get Dictionary Value" with the key text (from Contents of URL) and "Show Result".',
                           fr: 'Après « Fin si », ajoute « Obtenir la valeur du dictionnaire » avec la clé text (du contenu de l\'URL) et « Afficher le résultat ».' },
  WatchQuickGroup:       { es: '⚡ Acciones rápidas',               en: '⚡ Quick actions',                fr: '⚡ Actions rapides' },
  WatchCopy:             { es: 'Copiar',                           en: 'Copy',                           fr: 'Copier' },
  WatchCopied:           { es: 'Copiado ✓',                        en: 'Copied ✓',                       fr: 'Copié ✓' },
  WatchHowTo:            { es: 'Cómo crear cada atajo (una vez)',  en: 'How to create each shortcut (once)', fr: 'Créer chaque raccourci (une fois)' },
  WatchStep1:            { es: 'En el iPhone abre Atajos → «+» → añade la acción «Obtener contenido de URL» y pega el enlace.',
                           en: 'On the iPhone open Shortcuts → "+" → add the "Get Contents of URL" action and paste the link.',
                           fr: 'Sur l\'iPhone ouvre Raccourcis → « + » → ajoute l\'action « Obtenir le contenu de l\'URL » et colle le lien.' },
  WatchStep2:            { es: 'Añade debajo la acción «Mostrar resultado» para ver la respuesta en el reloj.',
                           en: 'Below it add the "Show Result" action to see the answer on the watch.',
                           fr: 'Ajoute en dessous l\'action « Afficher le résultat » pour voir la réponse sur la montre.' },
  WatchStep3:            { es: 'Ponle nombre (p. ej. «Serie hecha»), toca ⓘ y activa «Mostrar en el Apple Watch».',
                           en: 'Name it (e.g. "Set done"), tap ⓘ and turn on "Show on Apple Watch".',
                           fr: 'Nomme-le (ex. « Série faite »), touche ⓘ et active « Afficher sur l\'Apple Watch ».' },
  WatchStep4:            { es: 'En el reloj lánzalos desde la app Atajos, como complicación en la esfera o diciendo «Oye Siri, serie hecha».',
                           en: 'On the watch run them from the Shortcuts app, as a watch-face complication or by saying "Hey Siri, set done".',
                           fr: 'Sur la montre lance-les depuis l\'app Raccourcis, en complication du cadran ou en disant « Dis Siri, série faite ».' },
  WatchStepNote:         { es: 'Abre el entreno en FitCycle en el iPhone. Si el iPhone se bloquea, el reloj sigue funcionando y la app se pone al día al desbloquearlo.',
                           en: 'Open the workout in FitCycle on the iPhone. If the iPhone locks, the watch keeps working and the app catches up when you unlock it.',
                           fr: 'Ouvre la séance dans FitCycle sur l\'iPhone. S\'il se verrouille, la montre continue de fonctionner et l\'app se met à jour au déverrouillage.' },
  WatchMovedToast:       { es: '⌚ Actualizado desde el Apple Watch', en: '⌚ Updated from the Apple Watch', fr: '⌚ Mis à jour depuis l\'Apple Watch' },
  WatchFinishedHint:     { es: '⌚ Última serie hecha. Pulsa Finalizar para guardar el entreno.',
                           en: '⌚ Last set done. Tap Finish to save the workout.',
                           fr: '⌚ Dernière série faite. Appuie sur Terminer pour enregistrer la séance.' },

  // === Offline ===
  WorkoutSavedOffline: { es: 'Guardado localmente. Se sincronizará al reconectar.', en: 'Saved locally. Will sync when back online.', fr: 'Sauvegardé localement. Sera synchronisé en ligne.' },
  MeasSavedOffline:    { es: 'Medida guardada localmente. Se sincronizará al reconectar.', en: 'Saved locally. Will sync when back online.', fr: 'Sauvegardé localement. Sera synchronisé en ligne.' },
  SyncComplete:        { es: 'Datos sincronizados',                       en: 'Data synced',                        fr: 'Données synchronisées' },
};

// DayOfWeek in .NET: Sunday=0 ... Saturday=6
const dayKeys = ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday'];

/**
 * Translate a key, with optional format args.
 * t('ErrorFmt', 'oops') => "Error: oops"
 */
export function t(key, ...args) {
  const entry = Strings[key];
  let val;
  if (entry) {
    val = entry[_lang] ?? entry['es'] ?? key;
  } else {
    val = key;
  }
  if (args.length > 0) {
    args.forEach((arg, i) => {
      val = val.replace(`{${i}}`, arg);
    });
  }
  return val;
}

/**
 * Get the translated day name.
 * @param {number} day — 0=Sunday .. 6=Saturday (matches .NET DayOfWeek)
 */
export function dayName(day) {
  const key = dayKeys[day];
  return key ? t(key) : String(day);
}

/**
 * Translate a muscle group given its Spanish name.
 */
export function muscleGroup(spanishName) {
  if (_lang === 'es') return spanishName;
  const key = `MG_${spanishName}`;
  const entry = Strings[key];
  if (entry && entry[_lang]) return entry[_lang];
  return spanishName;
}

/**
 * Translate an exercise name given its Spanish name (as stored in DB).
 */
export function exerciseName(spanishName) {
  if (_lang === 'es') return spanishName;
  const key = `EX_${spanishName}`;
  const entry = Strings[key];
  if (entry && entry[_lang]) return entry[_lang];
  return spanishName;
}

/**
 * Set the active language and persist to localStorage.
 */
export function setLanguage(lang) {
  _lang = lang;
  localStorage.setItem('app_language', lang);
}

/**
 * Get the current language code.
 */
export function currentLanguage() {
  return _lang;
}

/**
 * Available language codes.
 */
export const availableLanguages = ['es', 'en', 'fr'];

/**
 * Display name for a language code.
 */
export function languageDisplayName(lang) {
  switch (lang) {
    case 'es': return 'Español';
    case 'en': return 'English';
    case 'fr': return 'Français';
    default: return lang;
  }
}

/**
 * Initialize: load language from localStorage.
 */
export function init() {
  _lang = localStorage.getItem('app_language') || 'es';
}
