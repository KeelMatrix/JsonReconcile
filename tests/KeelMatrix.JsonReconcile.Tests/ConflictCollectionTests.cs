using System.Collections;
using System.Text;
using Xunit;

namespace KeelMatrix.JsonReconcile.Tests;

public class ConflictCollectionTests
{
    [Theory]
    [InlineData("0", "1", "2", JsonReconcileStatus.Conflict, "")]
    [InlineData("""{"b":10,"a":0}""", """{"b":11,"a":1}""", """{"b":12,"a":2}""", JsonReconcileStatus.Conflict, "/a", "/b")]
    [InlineData("0", "0", "0", JsonReconcileStatus.Merged)]
    [InlineData("?", "0", "0", JsonReconcileStatus.Rejected)]
    public void CompletedResultKeepsItsEntries(string original, string ours, string theirs,
        JsonReconcileStatus status, params string[] paths)
    {
        var buffers = new[] { original, ours, theirs }.Select(Encoding.UTF8.GetBytes).ToArray();
        var result = JsonReconciler.Reconcile(buffers[0], buffers[1], buffers[2]);
        foreach (var input in buffers) Array.Clear(input, 0, input.Length);

        Assert.Equal(status, result.Status);
        var conflicts = result.Conflicts;
        var generic = (IList<JsonConflict>)conflicts;
        var list = (IList)conflicts;
        var sync = list.SyncRoot;
        Assert.False(sync is Array);
        if (sync is IList synchronizedList) Assert.True(synchronizedList.IsReadOnly);
        if (sync is ICollection<JsonConflict> synchronizedEntries) Assert.True(synchronizedEntries.IsReadOnly);
        Assert.True(list.IsReadOnly);
        Assert.True(generic.IsReadOnly);
        Assert.Throws<NotSupportedException>(generic.Clear);
        Assert.Throws<NotSupportedException>(list.Clear);
        Assert.Equal(paths.Length, conflicts.Count);
        if (paths.Length > 0)
        {
            var entry = conflicts[conflicts.Count - 1];
            Assert.Throws<NotSupportedException>(() => generic[0] = entry);
            Assert.Throws<NotSupportedException>(() => list[0] = entry);
            Assert.Throws<NotSupportedException>(() => generic.Add(entry));
            Assert.Throws<NotSupportedException>(() => list.Add(entry));
            Assert.Throws<NotSupportedException>(() => generic.Insert(0, entry));
            Assert.Throws<NotSupportedException>(() => list.Insert(0, entry));
            Assert.Throws<NotSupportedException>(() => generic.Remove(entry));
            Assert.Throws<NotSupportedException>(() => list.Remove(entry));
            Assert.Throws<NotSupportedException>(() => generic.RemoveAt(0));
            Assert.Throws<NotSupportedException>(() => list.RemoveAt(0));
        }

        Assert.Equal(paths, conflicts.Select(c => c.Path));
        Assert.Equal(paths, ((IEnumerable)list).Cast<JsonConflict>().Select(c => c.Path));
        for (int i = 0; i < paths.Length; i++)
        {
            var item = conflicts[i];
            Assert.Same(item, list[i]);
            Assert.Same(item, generic[i]);
            Assert.Equal(paths[i], item.Path);
            Assert.Equal(JsonConflictKind.Value, item.Kind);
            Assert.Equal(i * 10, item.Base.Value.GetInt32());
            Assert.Equal(i * 10 + 1, item.Ours.Value.GetInt32());
            Assert.Equal(i * 10 + 2, item.Theirs.Value.GetInt32());
        }
    }
}
