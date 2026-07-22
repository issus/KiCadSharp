namespace OriginalCircuit.KiCad.Connectivity.Internal;

/// <summary>Disjoint-set (union-find) with path compression and union by rank.</summary>
internal sealed class UnionFind
{
    private readonly List<int> _parent = [];
    private readonly List<int> _rank = [];

    /// <summary>Adds a new singleton set and returns its id.</summary>
    public int Add()
    {
        int id = _parent.Count;
        _parent.Add(id);
        _rank.Add(0);
        return id;
    }

    /// <summary>Finds the representative of the set containing <paramref name="x"/>.</summary>
    public int Find(int x)
    {
        while (_parent[x] != x)
        {
            _parent[x] = _parent[_parent[x]];
            x = _parent[x];
        }
        return x;
    }

    /// <summary>Merges the sets containing <paramref name="a"/> and <paramref name="b"/>.</summary>
    public void Union(int a, int b)
    {
        int ra = Find(a), rb = Find(b);
        if (ra == rb)
            return;
        if (_rank[ra] < _rank[rb])
            (ra, rb) = (rb, ra);
        _parent[rb] = ra;
        if (_rank[ra] == _rank[rb])
            _rank[ra]++;
    }
}
