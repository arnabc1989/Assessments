namespace UrlShortener.Api.Agent
{
    /// <summary>
    /// Builds a dependency graph over a set of <see cref="StageNode"/> instances,
    /// validates it for cycles, and produces an ordered list of "levels" where each
    /// level is a group of stages that may execute in parallel (all of a level's
    /// dependencies are satisfied by the previous levels).
    /// </summary>
    public class DependencyGraph
    {
        private readonly Dictionary<string, StageNode> _nodes;

        public DependencyGraph(IEnumerable<StageNode> stages)
        {
            _nodes = stages.ToDictionary(s => s.Name, s => s);
        }

        /// <summary>
        /// Validates the graph for missing dependencies and cycles.
        /// Throws <see cref="InvalidOperationException"/> if the graph is invalid.
        /// </summary>
        public void Validate()
        {
            foreach (var node in _nodes.Values)
            {
                foreach (var dep in node.DependsOn)
                {
                    if (!_nodes.ContainsKey(dep))
                        throw new InvalidOperationException($"Stage '{node.Name}' depends on unknown stage '{dep}'.");
                }
            }

            var visiting = new HashSet<string>();
            var visited = new HashSet<string>();

            void Visit(string name)
            {
                if (visited.Contains(name)) return;
                if (visiting.Contains(name))
                    throw new InvalidOperationException($"Cycle detected in orchestration DAG at stage '{name}'.");

                visiting.Add(name);
                foreach (var dep in _nodes[name].DependsOn)
                    Visit(dep);
                visiting.Remove(name);
                visited.Add(name);
            }

            foreach (var name in _nodes.Keys)
                Visit(name);
        }

        /// <summary>
        /// Produces a topologically-sorted list of execution levels. Stages within the
        /// same level have all dependencies satisfied and can run concurrently when
        /// <see cref="StageNode.IsParallel"/> is true for all of them; otherwise they
        /// are still grouped together but the orchestrator will run them sequentially.
        /// </summary>
        public List<List<StageNode>> GetExecutionLevels()
        {
            Validate();

            var levels = new List<List<StageNode>>();
            var completed = new HashSet<string>();
            var remaining = new HashSet<string>(_nodes.Keys);

            while (remaining.Count > 0)
            {
                var ready = remaining
                    .Where(name => _nodes[name].DependsOn.All(completed.Contains))
                    .ToList();

                if (ready.Count == 0)
                    throw new InvalidOperationException("Unable to resolve execution order; possible cycle or unmet dependency.");

                levels.Add(ready.Select(name => _nodes[name]).ToList());
                foreach (var name in ready)
                {
                    completed.Add(name);
                    remaining.Remove(name);
                }
            }

            return levels;
        }

        public StageNode? GetStage(string name) => _nodes.TryGetValue(name, out var node) ? node : null;

        public IReadOnlyCollection<StageNode> Stages => _nodes.Values;
    }
}
