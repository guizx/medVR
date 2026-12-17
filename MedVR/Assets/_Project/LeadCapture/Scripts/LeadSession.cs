using UnityEngine;

namespace MedTotemGames
{
    /// <summary>
    /// Aluno identificado na captura de leads. Fica somente em memória: nada é gravado no totem.
    /// </summary>
    public static class LeadSession
    {
        public static string StudentName { get; private set; } = string.Empty;
        public static bool HasStudent => !string.IsNullOrEmpty(StudentName);

        // O projeto entra em Play sem recarregar o domínio, então o estado estático precisa ser limpo aqui.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Clear()
        {
            StudentName = string.Empty;
        }

        public static void SetStudent(string studentName)
        {
            StudentName = studentName == null ? string.Empty : studentName.Trim();
        }
    }
}
