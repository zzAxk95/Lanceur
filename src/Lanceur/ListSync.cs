using System.Collections.ObjectModel;

namespace Lanceur;

/// <summary>Met à jour une liste affichée sans la recréer : les lignes inchangées restent en place à l'écran.</summary>
public static class ListSync
{
    /// <param name="refresh">Reporte sur la ligne affichée (premier argument) le contenu voulu (second).</param>
    /// <returns>Les éléments réellement nouveaux.</returns>
    public static List<T> Update<T>(ObservableCollection<T> shown, IReadOnlyList<T> wanted, Func<T, T, bool> isSame, Action<T, T> refresh)
    {
        var added = new List<T>();
        for (int i = 0; i < wanted.Count; i++)
        {
            int found = IndexOf(shown, wanted[i], from: i, isSame);
            if (found < 0)
            {
                shown.Insert(i, wanted[i]);
                added.Add(wanted[i]);
                continue;
            }
            if (found != i) shown.Move(found, i);
            refresh(shown[i], wanted[i]);
        }
        while (shown.Count > wanted.Count) shown.RemoveAt(shown.Count - 1);
        return added;
    }

    private static int IndexOf<T>(ObservableCollection<T> shown, T item, int from, Func<T, T, bool> isSame)
    {
        for (int i = from; i < shown.Count; i++)
        {
            if (isSame(shown[i], item)) return i;
        }
        return -1;
    }
}
