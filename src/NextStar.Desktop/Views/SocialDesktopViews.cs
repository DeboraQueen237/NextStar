using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using NextStar.Desktop.Controls;
using NextStar.Desktop.Services;
using NextStar.Domain;
using NextStar.Infrastructure.Services;
using V = NextStar.Desktop.Controls.VisualControlsFactory;

namespace NextStar.Desktop.Views;

public static class SocialDesktopViews
{
    private static SocialChannel? selectedChannel;
    private static bool bookmarksOnly;
    private static VideoCategory? selectedVideoCategory;
    private static string selectedRoom = "Vestiaire Pro";
    private static string socialSearch = string.Empty;
    private static Guid? selectedClipId;

    public static FrameworkElement BuildSocial(NextStarDesktopRepository repo, DesktopAppState state, Action refresh)
    {
        var root = new StackPanel();
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 18) };
        var actions = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom };
        actions.Children.Add(V.ActionButton("↻ " + state.T("Sync Actu BBC Sport", "Sync BBC Football RSS"), "outline", async (_, _) =>
        {
            var added = await repo.SyncLiveFootballNewsAsync();
            state.ShowToast(state.T("Flux actualisé", "Feed Synced"), state.T($"{added} nouvel(s) article(s) synchronisé(s).", $"{added} new article(s) synced."), "info");
            refresh();
        }));
        actions.Children.Add(V.ActionButton("🎯 " + state.T("Poster & Détecter Vidéo IA", "Post & AI Scout Video"), "gold", (_, _) => state.Navigate("vision")));
        actions.Children.Add(V.ActionButton("＋ " + state.T("Nouvelle publication", "New Post"), "primary", (_, _) => OpenPostComposer(repo, state, refresh)));
        DockPanel.SetDock(actions, Dock.Right);
        header.Children.Add(actions);
        header.Children.Add(PageHeader(state));
        root.Children.Add(header);

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.62, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.92, GridUnitType.Star) });

        var feed = new StackPanel();

        // Search + Hashtag Filter Bar
        var searchRow = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
        var searchBox = V.StyledInput(socialSearch, state.T("Rechercher un joueur, club, actu ou #hashtag…", "Search player, club, news or #hashtag…"));
        var clearBtn = !string.IsNullOrWhiteSpace(socialSearch)
            ? V.ActionButton("✕", "outline", (_, _) => { socialSearch = string.Empty; refresh(); })
            : null;
        var searchButton = V.ActionButton("⌕ " + state.T("Filtrer", "Filter"), "outline", (_, _) => { socialSearch = searchBox.Text.Trim(); refresh(); });
        searchBox.KeyDown += (_, e) => { if (e.Key == Key.Enter) { socialSearch = searchBox.Text.Trim(); refresh(); } };
        if (clearBtn is not null) { DockPanel.SetDock(clearBtn, Dock.Right); searchRow.Children.Add(clearBtn); }
        DockPanel.SetDock(searchButton, Dock.Right);
        searchRow.Children.Add(searchButton);
        searchRow.Children.Add(searchBox);
        feed.Children.Add(searchRow);

        // Channel + Bookmarks Tabs
        var filter = new WrapPanel { Margin = new Thickness(0, 0, 0, 12) };
        AddFilter(filter, state.T("Tout le flux", "All Feed"), null, false, state, refresh);
        foreach (var channel in Enum.GetValues<SocialChannel>())
            AddFilter(filter, ChannelLabel(channel, state), channel, false, state, refresh);
        AddFilter(filter, "★ " + state.T("Favoris", "Saved"), null, true, state, refresh);
        feed.Children.Add(filter);

        var posts = repo.GetSocialPosts(selectedChannel, bookmarksOnly, socialSearch);
        if (posts.Count == 0)
        {
            var empty = new StackPanel { Margin = new Thickness(14) };
            empty.Children.Add(new TextBlock { Text = state.T("Aucune publication pour ce filtre.", "No posts match this filter."), FontSize = 17, FontWeight = FontWeights.Bold }.Also(text => text.SetResourceReference(TextBlock.ForegroundProperty, "FgHeading")));
            empty.Children.Add(new TextBlock { Text = state.T("Réinitialisez le filtre ou publiez une note scouting / vidéo de jeune talent.", "Reset the filter or share a scouting note / youth talent clip."), FontSize = 12, Margin = new Thickness(0, 6, 0, 12), TextWrapping = TextWrapping.Wrap }.Also(text => text.SetResourceReference(TextBlock.ForegroundProperty, "FgMuted")));
            var emptyBtns = new WrapPanel();
            emptyBtns.Children.Add(V.ActionButton(state.T("Tout afficher", "Show All"), "outline", (_, _) => { selectedChannel = null; bookmarksOnly = false; socialSearch = string.Empty; refresh(); }));
            emptyBtns.Children.Add(V.ActionButton("＋ " + state.T("Publier", "Create Post"), "primary", (_, _) => OpenPostComposer(repo, state, refresh)));
            empty.Children.Add(emptyBtns);
            feed.Children.Add(V.Card(state, empty));
        }

        foreach (var post in posts.Take(40))
            feed.Children.Add(BuildPostCard(repo, state, post, refresh));

        Grid.SetColumn(feed, 0);
        grid.Children.Add(feed);

        // Right Column: Locker Room Multi-Room Chat + Follow Academies + Trending Hashtags
        var side = new StackPanel();
        side.Children.Add(BuildRoomPanel(repo, state, refresh));
        side.Children.Add(BuildFollowPanel(repo, state, refresh));
        side.Children.Add(BuildTrendingPanel(state, refresh));
        Grid.SetColumn(side, 2);
        grid.Children.Add(side);
        root.Children.Add(grid);
        return root;
    }

    public static FrameworkElement BuildVideos(NextStarDesktopRepository repo, DesktopAppState state, Action refresh)
    {
        var clips = repo.GetVideoClips(selectedVideoCategory);
        var root = new StackPanel();
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 18) };
        var actions = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom };
        actions.Children.Add(V.ActionButton("＋ " + state.T("Importer une vidéo PC", "Import PC Video"), "primary", (_, _) => ImportVideo(repo, state, refresh)));
        actions.Children.Add(V.ActionButton("🎯 " + state.T("Détection Talent Vidéo IA", "AI Video Talent Scout"), "gold", (_, _) => state.Navigate("vision")));
        DockPanel.SetDock(actions, Dock.Right);
        header.Children.Add(actions);
        header.Children.Add(PageHeader(state, state.T("Footballeurs en action · Jeunes talents U16/U17/U20 · Coupe du Monde · Actualités", "Footballers in action · U16/U17/U20 Wonderkids · World Cup · Football News")));
        root.Children.Add(header);

        var filters = new WrapPanel { Margin = new Thickness(0, 0, 0, 14) };
        AddVideoFilter(filters, state.T("Toutes les vidéos", "All Videos"), null, state, refresh);
        foreach (var category in Enum.GetValues<VideoCategory>())
            AddVideoFilter(filters, VideoCategoryLabel(category, state), category, state, refresh);
        root.Children.Add(filters);

        if (clips.Count == 0)
        {
            var empty = new StackPanel { Margin = new Thickness(14) };
            empty.Children.Add(new TextBlock { Text = state.T("Aucune vidéo dans cette catégorie.", "No videos in this category."), FontSize = 18, FontWeight = FontWeights.Bold }.Also(text => text.SetResourceReference(TextBlock.ForegroundProperty, "FgHeading")));
            empty.Children.Add(new TextBlock { Text = state.T("Importez une vidéo de match ou de démonstration depuis votre PC ou consultez toutes les catégories.", "Import match or skills footage from your PC or browse all categories."), Margin = new Thickness(0, 6, 0, 12), FontSize = 12, TextWrapping = TextWrapping.Wrap }.Also(text => text.SetResourceReference(TextBlock.ForegroundProperty, "FgMuted")));
            var btns = new WrapPanel();
            btns.Children.Add(V.ActionButton(state.T("Toutes les vidéos", "All Videos"), "outline", (_, _) => { selectedVideoCategory = null; refresh(); }));
            btns.Children.Add(V.ActionButton("＋ " + state.T("Importer un extrait", "Import Clip"), "primary", (_, _) => ImportVideo(repo, state, refresh)));
            empty.Children.Add(btns);
            root.Children.Add(V.Card(state, empty));
            return root;
        }

        var selected = clips.FirstOrDefault(clip => clip.Id == selectedClipId) ?? clips[0];
        selectedClipId = selected.Id;

        var preview = new Grid { Margin = new Thickness(0, 0, 0, 16) };
        preview.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.45, GridUnitType.Star) });
        preview.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
        preview.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var player = new MediaElement
        {
            Source = File.Exists(selected.VideoPath) ? new Uri(Path.GetFullPath(selected.VideoPath)) : null,
            LoadedBehavior = MediaState.Manual,
            UnloadedBehavior = MediaState.Close,
            Stretch = Stretch.Uniform,
            Height = 350,
            Volume = 0.75,
            ScrubbingEnabled = true
        };
        player.MediaFailed += (_, _) => state.ShowToast(state.T("Lecture impossible", "Playback failed"), state.T("Codec vidéo non pris en charge par Windows Media.", "Video codec not supported by Windows Media."), "warning");
        var mediaHost = new Border { Background = Brushes.Black, CornerRadius = new CornerRadius(14), BorderBrush = V.Hex("#22B8CF55"), BorderThickness = new Thickness(1.5), Padding = new Thickness(4), Child = player };
        Grid.SetColumn(mediaHost, 0);
        preview.Children.Add(mediaHost);

        var info = new StackPanel();
        info.Children.Add(V.Pill(VideoCategoryLabel(selected.Category, state), "gold").Also(p => p.Margin = new Thickness(0, 0, 0, 8)));
        var title = new TextBlock { Text = state.IsEn && !string.IsNullOrWhiteSpace(selected.TitleEn) ? selected.TitleEn : selected.TitleFr, FontSize = 20, FontWeight = FontWeights.ExtraBold, TextWrapping = TextWrapping.Wrap };
        title.SetResourceReference(TextBlock.ForegroundProperty, "FgHeading");
        info.Children.Add(title);
        info.Children.Add(new TextBlock { Text = $"⚽ {selected.PlayerFeatured} · {selected.ClubOrCompetition} · ⏱ {selected.DurationDisplay} · 👁 {selected.ViewsCount:N0}", FontSize = 11.5, Margin = new Thickness(0, 8, 0, 10) }.Also(text => text.SetResourceReference(TextBlock.ForegroundProperty, "FgMuted")));
        info.Children.Add(new TextBlock { Text = state.IsEn ? selected.DescriptionEn : selected.DescriptionFr, TextWrapping = TextWrapping.Wrap, FontSize = 12.5, LineHeight = 18 }.Also(text => text.SetResourceReference(TextBlock.ForegroundProperty, "FgPrimary")));

        var controls = new WrapPanel { Margin = new Thickness(0, 16, 0, 8) };
        controls.Children.Add(V.ActionButton("▶ " + state.T("Lire la vidéo", "Play Video"), "primary", (_, _) => { repo.IncrementVideoView(selected.Id); player.Play(); }));
        controls.Children.Add(V.ActionButton("Ⅱ " + state.T("Pause", "Pause"), "outline", (_, _) => player.Pause()));
        controls.Children.Add(V.ActionButton("■ " + state.T("Stop", "Stop"), "outline", (_, _) => player.Stop()));
        controls.Children.Add(V.ActionButton($"❤️ {selected.LikesCount}", selected.IsLikedByMe ? "gold" : "outline", (_, _) => { repo.IncrementVideoLike(selected.Id); refresh(); }));
        info.Children.Add(controls);

        info.Children.Add(V.ActionButton("🎯 " + state.T("ANALYSER CE TALENT PAR IA EN 1 CLIC", "1-CLICK AI TALENT DETECTION ON THIS CLIP"), "gold", (_, _) =>
        {
            player.Stop();
            state.LaunchVisionWithClip(selected.VideoPath, selected.PlayerFeatured);
        }).Also(b => b.Margin = new Thickness(0, 6, 0, 0)));

        var videoInfoCard = V.Card(state, info, new Thickness(18), new Thickness(0));
        Grid.SetColumn(videoInfoCard, 2);
        preview.Children.Add(videoInfoCard);
        root.Children.Add(preview);

        var library = new WrapPanel();
        foreach (var clip in clips)
        {
            var c = clip;
            var isCurrent = c.Id == selected.Id;
            var clipTitle = state.IsEn && !string.IsNullOrWhiteSpace(c.TitleEn) ? c.TitleEn : c.TitleFr;
            var tile = new StackPanel { Width = 256 };
            var cover = V.LoadBitmapSafe(c.ThumbnailPhotoPath, 380);
            var poster = new Border
            {
                Height = 132,
                CornerRadius = new CornerRadius(10),
                BorderBrush = isCurrent ? V.Hex("#E5B95C") : Brushes.Transparent,
                BorderThickness = new Thickness(2),
                Background = cover is null ? V.Hex("#10233B") : new ImageBrush(cover) { Stretch = Stretch.UniformToFill, AlignmentY = AlignmentY.Top },
                Cursor = Cursors.Hand
            };
            poster.Child = new Border
            {
                Width = 42,
                Height = 42,
                CornerRadius = new CornerRadius(21),
                Background = V.Hex("#071426CC"),
                BorderBrush = V.Hex("#E5B95C"),
                BorderThickness = new Thickness(1.5),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock { Text = "▶", Foreground = V.Hex("#E5B95C"), FontSize = 18, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2, 0, 0, 0) }
            };
            poster.MouseLeftButtonUp += (_, _) => { selectedClipId = c.Id; refresh(); };
            tile.Children.Add(poster);
            tile.Children.Add(new TextBlock { Text = clipTitle, FontSize = 12.5, FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 9, 0, 3) }.Also(text => text.SetResourceReference(TextBlock.ForegroundProperty, "FgHeading")));
            tile.Children.Add(new TextBlock { Text = $"{c.PlayerFeatured} · {c.DurationDisplay} · ❤️ {c.LikesCount}", FontSize = 10.5, Margin = new Thickness(0, 0, 0, 8) }.Also(text => text.SetResourceReference(TextBlock.ForegroundProperty, "FgMuted")));

            var tileBtns = new WrapPanel();
            tileBtns.Children.Add(V.ActionButton(isCurrent ? "✓ " + state.T("À l'écran", "Active") : "▶ " + state.T("Choisir", "Watch"), isCurrent ? "primary" : "outline", (_, _) => { selectedClipId = c.Id; refresh(); }));
            tileBtns.Children.Add(V.ActionButton("🎯 IA", "gold", (_, _) => state.LaunchVisionWithClip(c.VideoPath, c.PlayerFeatured)));
            tile.Children.Add(tileBtns);

            var card = V.Card(state, tile, new Thickness(12), new Thickness(0, 0, 12, 12));
            if (isCurrent) card.BorderBrush = V.Hex("#E5B95C");
            library.Children.Add(card);
        }
        root.Children.Add(library);
        return root;
    }

    private static FrameworkElement BuildPostCard(NextStarDesktopRepository repo, DesktopAppState state, SocialPost post, Action refresh)
    {
        var content = new StackPanel();
        var header = new DockPanel();

        // Author Portrait Avatar
        var bmp = V.LoadBitmapSafe(post.AuthorPhotoPath, 96);
        var avatarEl = new Border
        {
            Width = 42,
            Height = 42,
            CornerRadius = new CornerRadius(21),
            Margin = new Thickness(0, 0, 11, 0),
            BorderBrush = V.Hex("#E5B95C"),
            BorderThickness = new Thickness(1.5),
            Background = bmp is not null ? new ImageBrush(bmp) { Stretch = Stretch.UniformToFill, AlignmentY = AlignmentY.Top } : V.Hex("#153A5B"),
            Child = bmp is null ? new TextBlock { Text = post.AuthorName.FirstOrDefault().ToString(), Foreground = Brushes.White, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } : null
        };
        DockPanel.SetDock(avatarEl, Dock.Left);
        header.Children.Add(avatarEl);

        var rightBadges = new WrapPanel { VerticalAlignment = VerticalAlignment.Top };
        if (!string.IsNullOrWhiteSpace(post.AuthorBadge))
            rightBadges.Children.Add(V.Pill(post.AuthorBadge, post.TalentDetectionPct.HasValue ? "gold" : "teal").Also(p => p.Margin = new Thickness(4, 0, 0, 0)));
        if (!string.IsNullOrWhiteSpace(post.SourceName))
            rightBadges.Children.Add(V.Pill(post.SourceName, "violet").Also(p => p.Margin = new Thickness(4, 0, 0, 0)));
        DockPanel.SetDock(rightBadges, Dock.Right);
        header.Children.Add(rightBadges);

        var author = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        author.Children.Add(new TextBlock { Text = $"{post.AuthorName} {(post.IsVerified ? "✓" : "")}  {post.AuthorHandle}", FontWeight = FontWeights.Bold, FontSize = 13 }.Also(text => text.SetResourceReference(TextBlock.ForegroundProperty, "FgHeading")));
        var date = post.SourcePublishedAt ?? post.CreatedAt;
        author.Children.Add(new TextBlock { Text = $"{post.AuthorRole} · {ChannelLabel(post.Channel, state)} · {date.ToLocalTime():dd MMM yyyy HH:mm}", FontSize = 10.5 }.Also(text => text.SetResourceReference(TextBlock.ForegroundProperty, "FgMuted")));
        header.Children.Add(author);
        content.Children.Add(header);

        // Vision AI Verdict Banner if attached
        if (post.TalentDetectionPct.HasValue || !string.IsNullOrWhiteSpace(post.TalentVerdictBadge))
        {
            var aiBanner = new Border
            {
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(10, 6, 10, 6),
                Margin = new Thickness(0, 10, 0, 2),
                Background = V.Hex("#E5B95C22"),
                BorderBrush = V.Hex("#E5B95C"),
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                Child = new TextBlock
                {
                    Text = $"🎯 VISION AI™ : {post.TalentVerdictBadge ?? $"{post.TalentDetectionPct:0.0}% Talent"} — {state.T("Cliquer pour ouvrir le labo IA", "Click to open Vision AI Lab")} →",
                    FontSize = 11.5,
                    FontWeight = FontWeights.Bold,
                    Foreground = V.Hex("#E5B95C")
                }
            };
            aiBanner.MouseLeftButtonUp += (_, _) => state.Navigate("vision");
            content.Children.Add(aiBanner);
        }

        // Tagged Player Link Chip
        if (post.TaggedPlayerId.HasValue && !string.IsNullOrWhiteSpace(post.TaggedPlayerName))
        {
            var pid = post.TaggedPlayerId.Value;
            var tagChip = V.ActionButton($"♟ {post.TaggedPlayerName} →", "outline", (_, _) => state.Navigate("player_detail", pid));
            tagChip.Margin = new Thickness(0, 8, 0, 0);
            tagChip.Padding = new Thickness(10, 4, 10, 4);
            tagChip.FontSize = 11;
            content.Children.Add(tagChip);
        }

        var text = new TextBlock { Text = state.IsEn && !string.IsNullOrWhiteSpace(post.ContentEn) ? post.ContentEn : post.ContentFr, TextWrapping = TextWrapping.Wrap, FontSize = 12.8, LineHeight = 18.5, Margin = new Thickness(0, 10, 0, 7) };
        text.SetResourceReference(TextBlock.ForegroundProperty, "FgPrimary");
        content.Children.Add(text);

        if (!string.IsNullOrWhiteSpace(post.Hashtags))
            content.Children.Add(new TextBlock { Text = post.Hashtags, Foreground = V.Hex("#22B8CF"), FontWeight = FontWeights.SemiBold, FontSize = 11.5, Margin = new Thickness(0, 0, 0, 8) });

        if (!string.IsNullOrWhiteSpace(post.SourceUrl))
        {
            var srcRow = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            srcRow.Children.Add(V.ActionButton("⧉ " + state.T("Copier lien source", "Copy source URL"), "outline", (_, _) =>
            {
                Clipboard.SetText(post.SourceUrl);
                state.ShowToast(state.T("Lien copié", "Link Copied"), post.SourceName, "info");
            }));
            content.Children.Add(srcRow);
        }

        if (post.MediaType == SocialMediaType.Image && !string.IsNullOrWhiteSpace(post.MediaPath) && File.Exists(post.MediaPath))
        {
            var image = V.LoadBitmapSafe(post.MediaPath, 680);
            if (image is not null)
            {
                content.Children.Add(new Border
                {
                    CornerRadius = new CornerRadius(12),
                    ClipToBounds = true,
                    Background = V.Hex("#071324"),
                    Margin = new Thickness(0, 4, 0, 8),
                    Child = new Image { Source = image, MaxHeight = 270, Stretch = Stretch.Uniform }
                });
            }
        }
        else if (post.MediaType == SocialMediaType.Video && !string.IsNullOrWhiteSpace(post.MediaPath) && File.Exists(post.MediaPath))
        {
            var media = new MediaElement
            {
                Source = new Uri(Path.GetFullPath(post.MediaPath)),
                LoadedBehavior = MediaState.Manual,
                UnloadedBehavior = MediaState.Close,
                Height = 230,
                Stretch = Stretch.Uniform
            };
            content.Children.Add(new Border { Background = Brushes.Black, CornerRadius = new CornerRadius(10), Child = media, Margin = new Thickness(0, 4, 0, 6) });
            var vidBtns = new WrapPanel();
            vidBtns.Children.Add(V.ActionButton("▶ " + state.T("Lire la vidéo", "Play clip"), "outline", (_, _) => media.Play()));
            vidBtns.Children.Add(V.ActionButton("Ⅱ", "outline", (_, _) => media.Pause()));
            vidBtns.Children.Add(V.ActionButton("🎯 " + state.T("Analyser par IA", "AI Analyze"), "gold", (_, _) =>
            {
                media.Stop();
                state.LaunchVisionWithClip(post.MediaPath, post.TaggedPlayerName ?? "Espoir Vidéo");
            }));
            content.Children.Add(vidBtns);
        }

        var actions = new WrapPanel { Margin = new Thickness(0, 10, 0, 6) };
        actions.Children.Add(V.ActionButton($"❤️ {post.LikesCount}", post.IsLikedByMe ? "gold" : "outline", (_, _) => { repo.ToggleLikePost(post.Id); refresh(); }));
        actions.Children.Add(V.ActionButton($"🔥 {post.FireCount}", post.IsFiredByMe ? "gold" : "outline", (_, _) => { repo.ToggleFirePost(post.Id); refresh(); }));
        actions.Children.Add(V.ActionButton(post.IsBookmarked ? "★ " + state.T("Favori", "Saved") : "☆ " + state.T("Sauvegarder", "Bookmark"), post.IsBookmarked ? "primary" : "outline", (_, _) => { repo.ToggleBookmarkPost(post.Id); refresh(); }));
        content.Children.Add(actions);

        foreach (var comment in post.Comments.OrderBy(comment => comment.CreatedAt).TakeLast(4))
        {
            var cRow = new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(9, 5, 9, 5), Margin = new Thickness(0, 3, 0, 3) };
            cRow.SetResourceReference(Border.BackgroundProperty, "BgSurface2");
            cRow.Child = new TextBlock
            {
                Text = $"{comment.AuthorName} ({comment.AuthorRole}) : {comment.Text}",
                TextWrapping = TextWrapping.Wrap,
                FontSize = 11
            }.Also(tb => tb.SetResourceReference(TextBlock.ForegroundProperty, "FgPrimary"));
            content.Children.Add(cRow);
        }

        var commentBox = V.StyledInput("", state.T("Écrire un commentaire…", "Write a comment…"));
        void SubmitComment()
        {
            if (!string.IsNullOrWhiteSpace(commentBox.Text))
            {
                repo.AddComment(post.Id, state.UserName, state.RoleLabel(state.UserRole), commentBox.Text);
                refresh();
            }
        }
        commentBox.KeyDown += (_, e) => { if (e.Key == Key.Enter) SubmitComment(); };
        var commentButton = V.ActionButton("↵", "outline", (_, _) => SubmitComment());
        var commentRow = new DockPanel { Margin = new Thickness(0, 7, 0, 0) };
        DockPanel.SetDock(commentButton, Dock.Right);
        commentRow.Children.Add(commentButton);
        commentRow.Children.Add(commentBox);
        content.Children.Add(commentRow);
        return V.Card(state, content, new Thickness(16), new Thickness(0, 0, 0, 12));
    }

    private static FrameworkElement BuildRoomPanel(NextStarDesktopRepository repo, DesktopAppState state, Action refresh)
    {
        var stack = new StackPanel();
        stack.Children.Add(new TextBlock { Text = "💬 " + state.T("Vestiaire & Salons d'Équipe", "Team Locker Room Chat"), FontSize = 14.5, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 10) }.Also(text => text.SetResourceReference(TextBlock.ForegroundProperty, "FgHeading")));

        string[] rooms = ["Vestiaire Pro", "Cellule Scouting", "Staff Tactique", "Suivi Carrière"];
        if (!rooms.Contains(selectedRoom)) selectedRoom = rooms[0];

        var roomSelect = new ComboBox { Margin = new Thickness(0, 0, 0, 8), Padding = new Thickness(8, 6, 8, 6), ItemsSource = rooms, SelectedItem = selectedRoom };
        roomSelect.SelectionChanged += (_, _) => { if (roomSelect.SelectedItem is string room) { selectedRoom = room; refresh(); } };
        stack.Children.Add(roomSelect);

        var messages = repo.GetRoomMessages(selectedRoom);
        var messagePanel = new StackPanel();
        foreach (var message in messages.TakeLast(30))
        {
            var bubble = new Border { CornerRadius = new CornerRadius(9), Padding = new Thickness(10, 7, 10, 7), Margin = new Thickness(0, 0, 0, 7) };
            bubble.SetResourceReference(Border.BackgroundProperty, "BgSurface2");
            var body = new StackPanel();
            body.Children.Add(new TextBlock { Text = $"{message.SenderName} ({message.SenderRole}) · {message.Timestamp.ToLocalTime():HH:mm}", FontSize = 9.5, FontWeight = FontWeights.Bold, Foreground = V.Hex("#22B8CF") });
            body.Children.Add(new TextBlock { Text = message.MessageText, FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 0) }.Also(text => text.SetResourceReference(TextBlock.ForegroundProperty, "FgPrimary")));
            if (!string.IsNullOrWhiteSpace(message.AttachmentLabel))
                body.Children.Add(new TextBlock { Text = "🎬 " + message.AttachmentLabel, FontSize = 10, FontWeight = FontWeights.SemiBold, Foreground = V.Hex("#E5B95C"), Margin = new Thickness(0, 3, 0, 0) });
            bubble.Child = body;
            messagePanel.Children.Add(bubble);
        }
        if (messages.Count == 0)
            messagePanel.Children.Add(new TextBlock { Text = state.T("Aucun message dans ce salon.", "No messages in this room yet."), FontSize = 11, Margin = new Thickness(2, 10, 2, 10) }.Also(text => text.SetResourceReference(TextBlock.ForegroundProperty, "FgMuted")));

        stack.Children.Add(new ScrollViewer { Content = messagePanel, MaxHeight = 290, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });

        var compose = V.StyledInput("", state.T("Message au vestiaire…", "Message the squad…"));
        void SendMsg()
        {
            if (!string.IsNullOrWhiteSpace(compose.Text))
            {
                repo.SendRoomMessage(selectedRoom, state.UserName, state.RoleLabel(state.UserRole), compose.Text);
                refresh();
            }
        }
        compose.KeyDown += (_, e) => { if (e.Key == Key.Enter) SendMsg(); };
        var send = V.ActionButton("➤", "primary", (_, _) => SendMsg());
        var row = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
        DockPanel.SetDock(send, Dock.Right);
        row.Children.Add(send);
        row.Children.Add(compose);
        stack.Children.Add(row);
        return V.Card(state, stack, new Thickness(14), new Thickness(0, 0, 0, 12));
    }

    private static FrameworkElement BuildFollowPanel(NextStarDesktopRepository repo, DesktopAppState state, Action refresh)
    {
        var stack = new StackPanel();
        stack.Children.Add(new TextBlock { Text = "🏟 " + state.T("Clubs & Académies Partenaires", "Partner Clubs & Academies"), FontSize = 14, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 10) }.Also(t => t.SetResourceReference(TextBlock.ForegroundProperty, "FgHeading")));

        foreach (var item in repo.GetFollowSuggestions())
        {
            var f = item;
            var row = new DockPanel { Margin = new Thickness(0, 4, 0, 6) };
            var btn = V.ActionButton(f.IsFollowing ? "✓ " + state.T("Suivi", "Following") : "＋ " + state.T("Suivre", "Follow"), f.IsFollowing ? "gold" : "outline", (_, _) =>
            {
                repo.ToggleFollow(f.Id);
                refresh();
            });
            btn.Padding = new Thickness(10, 5, 10, 5);
            btn.FontSize = 11;
            DockPanel.SetDock(btn, Dock.Right);
            row.Children.Add(btn);

            var bmp = V.LoadBitmapSafe(f.PhotoPath, 72);
            if (bmp is not null)
            {
                var av = new Border { Width = 34, Height = 34, CornerRadius = new CornerRadius(17), Margin = new Thickness(0, 0, 9, 0), Background = new ImageBrush(bmp) { Stretch = Stretch.UniformToFill, AlignmentY = AlignmentY.Top } };
                DockPanel.SetDock(av, Dock.Left);
                row.Children.Add(av);
            }

            var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            info.Children.Add(new TextBlock { Text = f.DisplayName, FontSize = 12, FontWeight = FontWeights.Bold, TextTrimming = TextTrimming.CharacterEllipsis }.Also(t => t.SetResourceReference(TextBlock.ForegroundProperty, "FgHeading")));
            info.Children.Add(new TextBlock { Text = state.IsEn ? f.SubtitleEn : f.SubtitleFr, FontSize = 10.5 }.Also(t => t.SetResourceReference(TextBlock.ForegroundProperty, "FgMuted")));
            row.Children.Add(info);
            stack.Children.Add(row);
        }

        return V.Card(state, stack, new Thickness(14), new Thickness(0, 0, 0, 12));
    }

    private static FrameworkElement BuildTrendingPanel(DesktopAppState state, Action refresh)
    {
        var stack = new StackPanel();
        stack.Children.Add(new TextBlock { Text = "🔥 " + state.T("Tendances Football", "Trending Hashtags"), FontSize = 14, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 8) }.Also(t => t.SetResourceReference(TextBlock.ForegroundProperty, "FgHeading")));

        var wrap = new WrapPanel();
        foreach (var tag in new[] { "#CAFAwards2026", "#GoldenBoy2026", "#VisionAI", "#LamineYamal", "#CarlosBaleba", "#RealMadrid", "#PSG", "#U16" })
        {
            var localTag = tag;
            var chip = V.ActionButton(localTag, socialSearch.Equals(localTag, StringComparison.OrdinalIgnoreCase) ? "gold" : "outline", (_, _) =>
            {
                socialSearch = socialSearch == localTag ? string.Empty : localTag;
                refresh();
            });
            chip.Padding = new Thickness(9, 4, 9, 4);
            chip.Margin = new Thickness(0, 0, 6, 6);
            chip.FontSize = 11;
            wrap.Children.Add(chip);
        }
        stack.Children.Add(wrap);
        return V.Card(state, stack, new Thickness(14), new Thickness(0));
    }

    private static void OpenPostComposer(NextStarDesktopRepository repo, DesktopAppState state, Action refresh)
    {
        var window = new Window { Title = state.T("Nouvelle publication réseau football", "New Football Social Post"), Width = 560, Height = 640, WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = System.Windows.Application.Current?.MainWindow, Background = state.Brush("BgWindow"), ResizeMode = ResizeMode.NoResize };
        var form = new StackPanel { Margin = new Thickness(22) };
        var channel = new ComboBox { ItemsSource = Enum.GetValues<SocialChannel>(), SelectedItem = selectedChannel ?? SocialChannel.Wonderkids, Padding = new Thickness(7) };

        var playerCombo = new ComboBox { Padding = new Thickness(7) };
        playerCombo.Items.Add(new ComboBoxItem { Content = state.T("— Aucun joueur identifié —", "— No tagged player —"), Tag = null });
        foreach (var pl in repo.SearchPlayers())
            playerCombo.Items.Add(new ComboBoxItem { Content = $"{pl.Name} ({pl.Club})", Tag = pl });
        playerCombo.SelectedIndex = 0;

        var text = new TextBox { MinHeight = 140, TextWrapping = TextWrapping.Wrap, AcceptsReturn = true, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(10) };
        text.SetResourceReference(Control.BackgroundProperty, "BgSurface2");
        text.SetResourceReference(Control.ForegroundProperty, "FgPrimary");
        var hashtagsBox = V.StyledInput("#NextStar #Scouting #Wonderkids");

        string? mediaPath = null;
        var mediaLabel = new TextBlock { Text = state.T("Aucun média joint", "No media attached"), Margin = new Thickness(0, 6, 0, 10), FontSize = 10.5 };
        mediaLabel.SetResourceReference(TextBlock.ForegroundProperty, "FgMuted");

        form.Children.Add(V.LabeledField(state.T("Canal", "Channel"), channel));
        form.Children.Add(V.LabeledField(state.T("Identifier un joueur de l'effectif", "Tag a squad player"), playerCombo));
        form.Children.Add(V.LabeledField(state.T("Votre publication", "Your post"), text));
        form.Children.Add(V.LabeledField("Hashtags", hashtagsBox));
        form.Children.Add(V.ActionButton("📎 " + state.T("Joindre photo ou vidéo (.jpg/.png/.mp4)", "Attach photo or video (.jpg/.png/.mp4)"), "outline", (_, _) =>
        {
            var dialog = new OpenFileDialog { Filter = "Média|*.jpg;*.jpeg;*.png;*.webp;*.mp4;*.mov;*.avi;*.mkv" };
            if (dialog.ShowDialog(window) == true) { mediaPath = dialog.FileName; mediaLabel.Text = "✓ " + Path.GetFileName(mediaPath); }
        }));
        form.Children.Add(mediaLabel);

        var btnRow = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        btnRow.Children.Add(V.ActionButton("✓ " + state.T("Publier sur le réseau", "Publish to Feed"), "primary", (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(text.Text)) { state.ShowToast(state.T("Publication vide", "Empty post"), state.T("Ajoutez un texte avant de publier.", "Write a post before publishing."), "warning"); return; }
            var extension = Path.GetExtension(mediaPath ?? string.Empty).ToLowerInvariant();
            var isVideo = extension is ".mp4" or ".mov" or ".avi" or ".mkv";
            var mediaType = mediaPath is null ? SocialMediaType.None : isVideo ? SocialMediaType.Video : SocialMediaType.Image;
            var tagged = (playerCombo.SelectedItem as ComboBoxItem)?.Tag as NextStar.Shared.PlayerCardDto;

            repo.CreateSocialPost(new SocialPost
            {
                AuthorName = state.UserName,
                AuthorHandle = "@" + state.UserName.Replace(" ", ""),
                AuthorRole = state.RoleLabel(state.UserRole),
                AuthorBadge = "CLUB PRO",
                AuthorPhotoPath = tagged?.PhotoPath,
                IsVerified = true,
                Channel = channel.SelectedItem is SocialChannel value ? value : SocialChannel.General,
                ContentFr = text.Text.Trim(),
                ContentEn = text.Text.Trim(),
                Hashtags = hashtagsBox.Text.Trim(),
                TaggedPlayerId = tagged?.Id,
                TaggedPlayerName = tagged?.Name,
                MediaPath = mediaPath,
                MediaType = mediaType
            }, state.UserName);
            window.Close();
            state.ShowToast(state.T("Publication ajoutée", "Post Published"), state.T("Partagée avec le club.", "Shared with your club."));
            refresh();
        }));

        btnRow.Children.Add(V.ActionButton("🎯 " + state.T("Ouvrir Vidéo dans Vision AI™", "Analyze Video in Vision AI™"), "gold", (_, _) =>
        {
            window.Close();
            if (!string.IsNullOrWhiteSpace(mediaPath))
                state.LaunchVisionWithClip(mediaPath, "Espoir Réseau");
            else
                state.Navigate("vision");
        }));

        form.Children.Add(btnRow);
        window.Content = new ScrollViewer { Content = form };
        window.ShowDialog();
    }

    private static void ImportVideo(NextStarDesktopRepository repo, DesktopAppState state, Action refresh)
    {
        var dialog = new OpenFileDialog { Filter = "Vidéos de football|*.mp4;*.mov;*.avi;*.mkv;*.wmv", CheckFileExists = true };
        if (dialog.ShowDialog(System.Windows.Application.Current?.MainWindow) != true) return;
        var name = Path.GetFileNameWithoutExtension(dialog.FileName);
        var added = repo.AddVideoClip(new FootballVideoClip
        {
            TitleFr = name,
            TitleEn = name,
            Category = VideoCategory.UserUpload,
            DurationDisplay = "Clip local",
            VideoPath = dialog.FileName,
            PlayerFeatured = name,
            ClubOrCompetition = state.Workspace,
            DescriptionFr = state.T("Extrait importé dans la médiathèque NextStar Desktop. Prêt pour l'analyse Vision AI™ en 1 clic.", "Clip imported into NextStar Desktop library. Ready for 1-click Vision AI™ talent detection."),
            DescriptionEn = "Clip imported into NextStar Desktop library. Ready for 1-click Vision AI™ talent detection."
        });
        selectedVideoCategory = null;
        selectedClipId = added.Id;
        state.ShowToast(state.T("Vidéo importée", "Video Imported"), name);
        refresh();
    }

    private static void AddFilter(Panel panel, string text, SocialChannel? channel, bool onlyBookmarks, DesktopAppState state, Action refresh)
    {
        bool active = onlyBookmarks ? bookmarksOnly : (!bookmarksOnly && selectedChannel == channel);
        panel.Children.Add(V.ActionButton(text, active ? "gold" : "outline", (_, _) =>
        {
            bookmarksOnly = onlyBookmarks;
            selectedChannel = onlyBookmarks ? null : channel;
            refresh();
        }));
    }

    private static void AddVideoFilter(Panel panel, string text, VideoCategory? category, DesktopAppState state, Action refresh)
    {
        panel.Children.Add(V.ActionButton(text, selectedVideoCategory == category ? "gold" : "outline", (_, _) => { selectedVideoCategory = category; refresh(); }));
    }

    private static string ChannelLabel(SocialChannel channel, DesktopAppState state) => channel switch
    {
        SocialChannel.News => "📰 " + state.T("Actualités", "News"),
        SocialChannel.Wonderkids => "💎 " + state.T("Pépites", "Wonderkids"),
        SocialChannel.LockerRoom => "💬 " + state.T("Vestiaire", "Locker Room"),
        SocialChannel.Mercato => "🔁 Mercato",
        _ => state.T("Général", "General")
    };

    private static string VideoCategoryLabel(VideoCategory category, DesktopAppState state) => category switch
    {
        VideoCategory.YoungTalent => "💎 " + state.T("Jeunes talents", "Young Talent"),
        VideoCategory.MatchAction => "⚽ " + state.T("Actions de match", "Match Action"),
        VideoCategory.SkillsDemo => "⚡ " + state.T("Démonstrations", "Skills Demos"),
        VideoCategory.FootballNews => "📰 " + state.T("Actualités Foot", "Football News"),
        _ => "📂 " + state.T("Mes imports", "My Uploads")
    };

    private static StackPanel PageHeader(DesktopAppState state)
    {
        var stack = new StackPanel();
        stack.Children.Add(new TextBlock { Text = "NEXTSTAR PULSE SOCIAL™ · RÉSEAU FOOTBALL & VESTIAIRE", FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = V.Hex("#22B8CF") });
        stack.Children.Add(new TextBlock { Text = state.T("Réseau Social Football, Mercato & Vestiaire d'Équipe", "Football Social Network, Mercato & Team Locker Room"), FontSize = 25, FontWeight = FontWeights.ExtraBold, Margin = new Thickness(0, 3, 0, 2) }.Also(text => text.SetResourceReference(TextBlock.ForegroundProperty, "FgHeading")));
        stack.Children.Add(new TextBlock { Text = state.T("Actualités réelles, détection vidéo de pépites, publications avec photos/vidéos, salons tactiques et suivi d'académies.", "Real football news, AI wonderkid clips, photo/video posts, tactical locker-room chat, and partner academies."), FontSize = 12.5, TextWrapping = TextWrapping.Wrap }.Also(text => text.SetResourceReference(TextBlock.ForegroundProperty, "FgMuted")));
        return stack;
    }

    private static StackPanel PageHeader(DesktopAppState state, string subtitle)
    {
        var stack = new StackPanel();
        stack.Children.Add(new TextBlock { Text = "NEXTSTAR TV · MÉDIATHÈQUE VIDÉO DESKTOP", FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = V.Hex("#E5B95C") });
        stack.Children.Add(new TextBlock { Text = state.T("Vidéos de Footballeurs en Action & Jeunes Talents", "Footballers in Action & Youth Talent Video Hub"), FontSize = 25, FontWeight = FontWeights.ExtraBold, Margin = new Thickness(0, 3, 0, 2) }.Also(text => text.SetResourceReference(TextBlock.ForegroundProperty, "FgHeading")));
        stack.Children.Add(new TextBlock { Text = subtitle, FontSize = 12.5 }.Also(text => text.SetResourceReference(TextBlock.ForegroundProperty, "FgMuted")));
        return stack;
    }

    private static T Also<T>(this T value, Action<T> action)
    {
        action(value);
        return value;
    }
}
