// Every test creates its own temporary Data folder, so tests can safely run in parallel.
[assembly: Parallelize(Scope = ExecutionScope.MethodLevel)]
