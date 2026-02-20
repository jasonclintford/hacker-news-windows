using HackerNews.Windows.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace HackerNews.Windows.Controls;

public sealed class HNItemTemplateSelector : DataTemplateSelector
{
    public DataTemplate? StoryTemplate { get; set; }
    public DataTemplate? CommentTemplate { get; set; }

    protected override DataTemplate SelectTemplateCore(object item)
    {
        if (item is HNItem hnItem && hnItem.Type == "comment")
        {
            return CommentTemplate ?? StoryTemplate ?? base.SelectTemplateCore(item);
        }

        return StoryTemplate ?? base.SelectTemplateCore(item);
    }
}

