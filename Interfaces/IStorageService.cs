using System.Threading.Tasks;
using TimeTrack;

namespace TimeTrack.Interfaces
{
    public interface IStorageService
    {
        Task SalvarAsync(TimeEntry entry);
    }
}
