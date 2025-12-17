using System;
using TimeTrack;

// Apenas para armazenar os dados salvos

namespace TimeTrack.Interfaces
{
    public interface IStorageService
    {
        void Salvar(TimeEntry entry);
    }
}
