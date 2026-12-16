using System.Threading.Tasks;

namespace SnakeGame
{
    internal class MainClass
    {
        private static async Task Main()
        {
            await Menu.Display();
        }
    }
}
