namespace ContainerFilterLists.Data
{
    public enum FilterNodeState
    {
        None,
        All
    }

    /// <summary>Display-only states computed for the editor tree.</summary>
    public enum FilterDisplayState
    {
        None,
        All,
        Specific,
        ActiveByParent
    }
}
