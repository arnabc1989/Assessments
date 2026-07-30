using System;
using System.Collections.Generic;
using System.Linq;
using UrlShortener.Api.Agent;
using Xunit;

namespace UrlShortener.Tests
{
    public class DependencyGraphTests
    {
        private class NoOpTask : IAgentTask
        {
            public NoOpTask(string name) => Name = name;
            public string Name { get; }
            public System.Threading.Tasks.Task<TaskResult> ExecuteAsync(PipelineContext context, System.Threading.CancellationToken ct = default) =>
                System.Threading.Tasks.Task.FromResult(TaskResult.Ok($"{Name} done"));
        }

        [Fact]
        public void GetExecutionLevels_OrdersSequentialStagesCorrectly()
        {
            var stages = new List<StageNode>
            {
                new() { Name = "A", Task = new NoOpTask("A"), DependsOn = new() },
                new() { Name = "B", Task = new NoOpTask("B"), DependsOn = new() { "A" } },
                new() { Name = "C", Task = new NoOpTask("C"), DependsOn = new() { "B" } }
            };

            var graph = new DependencyGraph(stages);
            var levels = graph.GetExecutionLevels();

            Assert.Equal(3, levels.Count);
            Assert.Equal("A", levels[0].Single().Name);
            Assert.Equal("B", levels[1].Single().Name);
            Assert.Equal("C", levels[2].Single().Name);
        }

        [Fact]
        public void GetExecutionLevels_GroupsParallelStagesIntoSameLevel()
        {
            var stages = new List<StageNode>
            {
                new() { Name = "Architecture", Task = new NoOpTask("Architecture"), DependsOn = new() },
                new() { Name = "Implement", Task = new NoOpTask("Implement"), DependsOn = new() { "Architecture" }, IsParallel = true },
                new() { Name = "Test", Task = new NoOpTask("Test"), DependsOn = new() { "Architecture" }, IsParallel = true },
                new() { Name = "Document", Task = new NoOpTask("Document"), DependsOn = new() { "Architecture" }, IsParallel = true }
            };

            var graph = new DependencyGraph(stages);
            var levels = graph.GetExecutionLevels();

            Assert.Equal(2, levels.Count);
            Assert.Equal(3, levels[1].Count);
            Assert.Contains(levels[1], s => s.Name == "Implement");
            Assert.Contains(levels[1], s => s.Name == "Test");
            Assert.Contains(levels[1], s => s.Name == "Document");
        }

        [Fact]
        public void Validate_ThrowsOnCycle()
        {
            var stages = new List<StageNode>
            {
                new() { Name = "A", Task = new NoOpTask("A"), DependsOn = new() { "B" } },
                new() { Name = "B", Task = new NoOpTask("B"), DependsOn = new() { "A" } }
            };

            var graph = new DependencyGraph(stages);
            Assert.Throws<InvalidOperationException>(() => graph.Validate());
        }

        [Fact]
        public void Validate_ThrowsOnUnknownDependency()
        {
            var stages = new List<StageNode>
            {
                new() { Name = "A", Task = new NoOpTask("A"), DependsOn = new() { "Missing" } }
            };

            var graph = new DependencyGraph(stages);
            Assert.Throws<InvalidOperationException>(() => graph.Validate());
        }
    }
}
