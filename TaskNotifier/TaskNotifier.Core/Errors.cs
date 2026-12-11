namespace TaskNotifier.Core;

/// <summary>Gitea non risponde (rete assente, VPN spenta o timeout).</summary>
public sealed class GiteaUnreachableException(Exception inner)
    : Exception("Gitea non raggiungibile", inner);
