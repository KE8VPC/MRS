using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
namespace MRS;
internal sealed record HelpTopic(string Title,string Text,string Path);
internal static class HelpTopics
{
    internal static List<HelpTopic> Load(string root){var list=new List<HelpTopic>();if(Directory.Exists(root))foreach(string file in Directory.EnumerateFiles(root,"*.md").Take(200)){if(new FileInfo(file).Length>256000)continue;string text=File.ReadAllText(file);list.Add(new(text.Split('\n').FirstOrDefault(l=>l.StartsWith("# "))?.TrimStart('#',' ').Trim()??System.IO.Path.GetFileNameWithoutExtension(file),text,file));}return list.OrderBy(t=>t.Title).ToList();}
    internal static IEnumerable<HelpTopic> Search(IEnumerable<HelpTopic> topics,string query){var terms=query.Split(' ',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);return topics.Where(t=>terms.All(w=>(t.Title+"\n"+t.Text).Contains(w,StringComparison.OrdinalIgnoreCase))).OrderByDescending(t=>terms.Count(w=>t.Title.Contains(w,StringComparison.OrdinalIgnoreCase))).ThenBy(t=>t.Title);}
}
internal sealed class HelpWindow:Window
{
    private readonly TextBox search=new(){Padding=new Thickness(6),ToolTip="Search keywords or function names; all words must match"};private readonly ListBox list=new(){DisplayMemberPath="Title",MinWidth=210};private readonly FlowDocumentScrollViewer document=new(){VerticalScrollBarVisibility=ScrollBarVisibility.Auto};private readonly List<HelpTopic> topics;
    internal HelpWindow(string root,string context)
    {
        Background=new SolidColorBrush(Color.FromRgb(16,23,34));Foreground=Brushes.Gainsboro;Title="M.R.S. Help · offline";Width=1000;Height=720;MinWidth=720;MinHeight=450;topics=HelpTopics.Load(root);var titleFactory=new FrameworkElementFactory(typeof(TextBlock));titleFactory.SetBinding(TextBlock.TextProperty,new Binding("Title"));titleFactory.SetValue(TextBlock.TextWrappingProperty,TextWrapping.Wrap);titleFactory.SetValue(TextBlock.MaxWidthProperty,230.0);list.DisplayMemberPath="";list.ItemTemplate=new DataTemplate{VisualTree=titleFactory};list.SetValue(ScrollViewer.HorizontalScrollBarVisibilityProperty,ScrollBarVisibility.Disabled);var grid=new Grid{Margin=new Thickness(12)};grid.RowDefinitions.Add(new(){Height=GridLength.Auto});grid.RowDefinitions.Add(new());grid.ColumnDefinitions.Add(new(){Width=new GridLength(260)});grid.ColumnDefinitions.Add(new(){Width=new GridLength(8)});grid.ColumnDefinitions.Add(new());Content=grid;Grid.SetColumnSpan(search,3);grid.Children.Add(search);Grid.SetRow(list,1);grid.Children.Add(list);Grid.SetRow(document,1);Grid.SetColumn(document,2);grid.Children.Add(document);search.TextChanged+=(_,_)=>{list.ItemsSource=HelpTopics.Search(topics,search.Text).ToList();list.SelectedIndex=0;if(list.Items.Count==0)Render("# No matching topics\nTry a shorter keyword, or clear the search to browse all topics.");};list.SelectionChanged+=(_,_)=>{if(list.SelectedItem is HelpTopic t)Render(t.Text);};list.ItemsSource=topics;list.SelectedItem=topics.FirstOrDefault(t=>t.Text.Contains("Context: "+context,StringComparison.OrdinalIgnoreCase))??topics.FirstOrDefault();if(topics.Count==0)Render("# Help files missing\nKeep the Help folder beside MRS.exe. Re-extract the complete release ZIP.");Loaded+=(_,_)=>search.Focus();
    }
    internal void SearchFor(string query)=>search.Text=query;
    internal void SelectFile(string fileName){var topic=topics.FirstOrDefault(t=>System.IO.Path.GetFileName(t.Path).Equals(fileName,StringComparison.OrdinalIgnoreCase));if(topic!=null){list.ItemsSource=topics;list.SelectedItem=topic;list.ScrollIntoView(topic);}}
    // Small "?" button for a section; opens that section's Help page (explanations moved off the screen, UI audit rule 1).
    internal static Button HelpButton(string fileName,string tip)
    {
        var button=new Button{Content="?",Width=24,Padding=new Thickness(0,1,0,1),Margin=new Thickness(4,0,4,0),VerticalAlignment=VerticalAlignment.Center,ToolTip=tip+"\nClick for the Help page."};
        System.Windows.Automation.AutomationProperties.SetName(button,"Help: "+fileName);
        button.Click+=(_,_)=>{var help=new HelpWindow(System.IO.Path.Combine(AppContext.BaseDirectory,"Help"),"");if(Window.GetWindow(button) is Window owner)help.Owner=owner;help.SelectFile(fileName);help.Show();};
        return button;
    }
    internal string SelectedTitle=>(list.SelectedItem as HelpTopic)?.Title??"";
    private static void AddLinks(Paragraph p,string text)=>AddInlines(p.Inlines,text);
    // Help pages are Markdown (UI audit #31: they showed raw ** and | table lines). Supports headings, bullets,
    // numbered lists, pipe tables, ``` blocks, **bold**, `code` and https links.
    private static void AddInlines(InlineCollection target,string text)
    {
        int start=0;
        foreach(System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(text,@"\*\*(?<b>[^*]+)\*\*|`(?<c>[^`]+)`|\[(?<lt>[^\]]+)\]\((?<lu>https://[^)\s]+)\)|(?<u>https://[^\s)]+)"))
        {
            if(m.Index>start)target.Add(new Run(text[start..m.Index]));
            if(m.Groups["b"].Success)target.Add(new Bold(new Run(m.Groups["b"].Value)));
            else if(m.Groups["c"].Success)target.Add(new Run(m.Groups["c"].Value){FontFamily=new FontFamily("Consolas"),Foreground=Brushes.LightSteelBlue});
            else{string url=m.Groups["lu"].Success?m.Groups["lu"].Value:m.Groups["u"].Value,label=m.Groups["lt"].Success?m.Groups["lt"].Value:url;
                if(Uri.TryCreate(url,UriKind.Absolute,out var uri)&&uri.Scheme=="https"){var link=new Hyperlink(new Run(label)){NavigateUri=uri,Foreground=Brushes.Aquamarine};link.RequestNavigate+=(_,e)=>{try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(e.Uri.AbsoluteUri){UseShellExecute=true});}catch(Exception ex){MessageBox.Show(ex.Message,"Open source link");}e.Handled=true;};target.Add(link);}
                else target.Add(new Run(m.Value));}
            start=m.Index+m.Length;
        }
        if(start<text.Length)target.Add(new Run(text[start..]));
    }
    internal static FlowDocument Markdown(string text)
    {
        var d=new FlowDocument{Foreground=Brushes.Gainsboro,Background=new SolidColorBrush(Color.FromRgb(16,23,34)),FontFamily=new FontFamily("Segoe UI"),FontSize=15,PagePadding=new Thickness(18)};
        var lines=text.Replace("\r","").Split('\n');var paragraph=new List<string>();List? list=null;
        void FlushParagraph(){if(paragraph.Count==0)return;var p=new Paragraph{Margin=new Thickness(0,0,0,10)};AddInlines(p.Inlines,string.Join(" ",paragraph));d.Blocks.Add(p);paragraph.Clear();}
        void EndList(){list=null;}
        for(int i=0;i<lines.Length;i++)
        {
            string raw=lines[i],line=raw.Trim();
            if(line.StartsWith("Context:")||line.StartsWith("Keywords:"))continue;
            if(line.StartsWith("```"))
            {
                FlushParagraph();EndList();var code=new List<string>();
                for(i++;i<lines.Length&&!lines[i].Trim().StartsWith("```");i++)code.Add(lines[i]);
                d.Blocks.Add(new Paragraph(new Run(string.Join("\n",code))){FontFamily=new FontFamily("Consolas"),FontSize=13,Background=new SolidColorBrush(Color.FromRgb(24,34,50)),Padding=new Thickness(8),Margin=new Thickness(0,0,0,10)});
                continue;
            }
            if(line.Length==0){FlushParagraph();EndList();continue;}
            if(line.StartsWith('#'))
            {
                FlushParagraph();EndList();int level=line.TakeWhile(c=>c=='#').Count();
                var h=new Paragraph{FontWeight=FontWeights.SemiBold,FontSize=level<=1?23:level==2?19:16,Foreground=Brushes.Aquamarine,Margin=new Thickness(0,level<=1?0:8,0,6)};AddInlines(h.Inlines,line.TrimStart('#',' '));d.Blocks.Add(h);continue;
            }
            if(line.StartsWith('|'))
            {
                FlushParagraph();EndList();var rows=new List<string[]>();
                for(;i<lines.Length&&lines[i].Trim().StartsWith('|');i++){string row=lines[i].Trim().Trim('|');if(System.Text.RegularExpressions.Regex.IsMatch(row,@"^[\s:\-|]+$"))continue;rows.Add(row.Split('|').Select(c=>c.Trim()).ToArray());}
                i--;
                int columns=rows.Count==0?0:rows.Max(r=>r.Length);if(columns==0)continue;
                var table=new Table{CellSpacing=0,Margin=new Thickness(0,0,0,12),BorderBrush=new SolidColorBrush(Color.FromRgb(53,68,91)),BorderThickness=new Thickness(1)};
                for(int c=0;c<columns;c++)table.Columns.Add(new TableColumn());
                var group=new TableRowGroup();table.RowGroups.Add(group);
                for(int r=0;r<rows.Count;r++)
                {
                    var tr=new TableRow();if(r==0){tr.FontWeight=FontWeights.SemiBold;tr.Background=new SolidColorBrush(Color.FromRgb(24,34,50));}
                    for(int c=0;c<columns;c++){var cell=new Paragraph{Margin=new Thickness(0)};AddInlines(cell.Inlines,c<rows[r].Length?rows[r][c]:"");tr.Cells.Add(new TableCell(cell){Padding=new Thickness(6,3,6,3),BorderBrush=new SolidColorBrush(Color.FromRgb(53,68,91)),BorderThickness=new Thickness(0,0,1,1)});}
                    group.Rows.Add(tr);
                }
                d.Blocks.Add(table);continue;
            }
            var bullet=System.Text.RegularExpressions.Regex.Match(line,@"^([-*]|\d+[.)])\s+(.*)$");
            if(bullet.Success)
            {
                FlushParagraph();bool numbered=char.IsDigit(bullet.Groups[1].Value[0]);
                if(list==null||(list.MarkerStyle==TextMarkerStyle.Decimal)!=numbered){list=new List{MarkerStyle=numbered?TextMarkerStyle.Decimal:TextMarkerStyle.Disc,Margin=new Thickness(0,0,0,10),Padding=new Thickness(22,0,0,0)};d.Blocks.Add(list);}
                var item=new Paragraph{Margin=new Thickness(0,0,0,3)};AddInlines(item.Inlines,bullet.Groups[2].Value);list.ListItems.Add(new ListItem(item));continue;
            }
            EndList();paragraph.Add(line);
        }
        FlushParagraph();
        return d;
    }
    private void Render(string text)=>document.Document=Markdown(text);
}
public partial class MainWindow
{
    private void OpenHelp(){string context=BroadcastTab.IsSelected?(FmTab.IsSelected?"FM":AmTab.IsSelected?"AM":"Broadcast"):P25Workspace.IsSelected?(trunkFollowingTab?.IsSelected==true?"Trunk following":"P25"):ProfessionalTab.IsSelected?(dmrTrunkFollowingTab?.IsSelected==true?"Trunk following":DmrTab.IsSelected?"NXDN":P25SystemsTab.IsSelected?"P25":trunkFollowingTab?.IsSelected==true?"Trunk following":"Paging"):WorkspaceTabs.SelectedItem is TabItem t?t.Header?.ToString()??"Overview":"Overview";if(SidebarTabs.IsKeyboardFocusWithin&&SidebarTabs.SelectedItem is TabItem sidebar)context=sidebar.Header?.ToString()??context;new HelpWindow(Path.Combine(AppContext.BaseDirectory,"Help"),context){Owner=this}.Show();}
    private void InitializeHelp(){PreviewKeyDown+=(_,e)=>{if(e.Key==Key.F1){e.Handled=true;OpenHelp();}};}
}
