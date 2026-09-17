using Cube;

// This line creates a new instance, and wraps the instance in a using statement so it's automatically disposed once we've exited the block.
using var game = new Game(800, 600, "LearnOpenTK");
game.Run();
