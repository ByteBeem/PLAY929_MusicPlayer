using System;
using System.Windows.Input;

namespace PLAY929.Models
{
    public class Track
    {
        public ICommand? PlayCommand { get; set; }

        public string Title { get; set; }
        public string Artist { get; set; }
        public string Album { get; set; }
        public string FilePath { get; set; }
        public TimeSpan Duration { get; set; }

        public Track(string title, string artist, string album, string filePath, TimeSpan duration , ICommand? playCommand = null)
        {
            Title = title;
            Artist = artist;
            Album = album;
            FilePath = filePath;
            Duration = duration;
            PlayCommand = playCommand;
        }
    }
}