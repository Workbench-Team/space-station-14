using System.Linq;
using Content.Shared.CCVar;
using Content.Shared.Database;
using Content.Shared.GameTicking;
using Content.Shared.Roles;
using Robust.Shared;
using Robust.Shared.Configuration;
using Robust.Shared.Prototypes;
using System.Net.Http;
using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text;

namespace Content.Server.Arumoon.BansNotifications
{
    /// <summary>
    /// Listen game events and send notifications to Discord
    /// </summary>
    public interface IBansNotificationsSystem
    {
        void RaiseLocalBanEvent(string username, DateTimeOffset? expires, string reason, NoteSeverity severity, string adminusername);

        void RaiseLocalJobBanEvent(string username, DateTimeOffset? expires, IReadOnlyList<BanRoleDef> roles,
            string reason, NoteSeverity severity, string adminusername);

        void RaiseLocalDepartmentBanEvent(string username, DateTimeOffset? expires, DepartmentPrototype department,
            string reason, NoteSeverity severity, string adminusername);
    }

    public sealed class BansNotificationsSystem : EntitySystem, IBansNotificationsSystem
    {
        [Dependency] private readonly IConfigurationManager _config = default!;
        [Dependency] private readonly IPrototypeManager _prototypeManager = default!;
        private ISawmill _sawmill = default!;
        private readonly HttpClient _httpClient = new();
        private string _webhookUrl = String.Empty;
        private string _serverName = String.Empty;

        public override void Initialize()
        {
            _sawmill = Logger.GetSawmill("bans_notifications");
            SubscribeLocalEvent<BanEvent>(OnBan);
            SubscribeLocalEvent<RoleBanEvent>(OnJobBan);
            SubscribeLocalEvent<DepartmentBanEvent>(OnDepartmentBan);
            _config.OnValueChanged(CCVars.DiscordBanWebhook, value => _webhookUrl = value, true);
            _config.OnValueChanged(CVars.GameHostName, value => _serverName = value, true);
        }

        public void RaiseLocalBanEvent(string username, DateTimeOffset? expires, string reason,
            NoteSeverity severity, string adminusername)
            => RaiseLocalEvent(new BanEvent(username, expires, reason, severity, adminusername));

        public void RaiseLocalJobBanEvent(string username, DateTimeOffset? expires, IReadOnlyList<BanRoleDef> roles,
            string reason, NoteSeverity severity, string adminusername)
            => RaiseLocalEvent(new RoleBanEvent(username, expires, roles, reason, severity, adminusername));

        public void RaiseLocalDepartmentBanEvent(string username, DateTimeOffset? expires, DepartmentPrototype department,
            string reason, NoteSeverity severity, string adminusername)
            => RaiseLocalEvent(new DepartmentBanEvent(username, expires, department, reason, severity, adminusername));

        private async void SendDiscordMessage(WebhookPayload payload)
        {
            var request = await _httpClient.PostAsync(_webhookUrl,
                new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json"));

            _sawmill.Debug($"Discord webhook json: {JsonSerializer.Serialize(payload)}");

            var content = await request.Content.ReadAsStringAsync();
            if (!request.IsSuccessStatusCode)
            {
                _sawmill.Error($"Discord returned bad status code when posting message: {request.StatusCode}\nResponse: {content}");
            }
        }

        public void OnBan(BanEvent e)
        {
            if (String.IsNullOrEmpty(_webhookUrl))
                return;

            var expires = e.Expires == null
                ? Loc.GetString("discord-permanent")
                : Loc.GetString("discord-expires-at", ("date", e.Expires));

            var message = Loc.GetString("discord-ban-msg",
                ("username", e.Username),
                ("expires", expires),
                ("reason", e.Reason));

            var payload = new WebhookPayload
            {
                Username = _serverName,
                Embeds = new List<Embed>
                {
                    new()
                    {
                        Description = message,
                        Color = SeverityToColor(e.Severity),
                        Footer = new EmbedFooter
                        {
                            Text = $"{e.AdminUsername}",
                            /*
                            IconUrl = string.IsNullOrWhiteSpace(_footerIconUrl) ? null : _footerIconUrl
                            */
                        },
                    },
                },
            };

            SendDiscordMessage(payload);
        }

        public void OnJobBan(RoleBanEvent e)
        {
            if (String.IsNullOrEmpty(_webhookUrl))
                return;

            var expires = e.Expires == null
                ? Loc.GetString("discord-permanent")
                : Loc.GetString("discord-expires-at", ("date", e.Expires));

            var roleNames = string.Join(", ", e.Roles.Select(ResolveRoleName));
            var message = Loc.GetString("discord-jobban-msg",
                ("username", e.Username),
                ("role", roleNames),
                ("expires", expires),
                ("reason", e.Reason));

            var payload = new WebhookPayload
            {
                Username = _serverName,
                /*
                AvatarUrl = string.IsNullOrWhiteSpace(_avatarUrl) ? null : _avatarUrl,
                */
                Embeds = new List<Embed>
                {
                    new()
                    {
                        Description = message,
                        Color = SeverityToColor(e.Severity),
                        Footer = new EmbedFooter
                        {
                            Text = $"{e.AdminUsername}",
                            /*
                            IconUrl = string.IsNullOrWhiteSpace(_footerIconUrl) ? null : _footerIconUrl
                            */
                        },
                    },
                },
            };

            SendDiscordMessage(payload);
        }

        public void OnDepartmentBan(DepartmentBanEvent e)
        {
            if (String.IsNullOrEmpty(_webhookUrl))
                return;
/*
            var payload = new WebhookPayload();
            var departamentLocName = Loc.GetString(string.Concat("department-", e.Department.ID));
            var expires = e.Expires == null ? Loc.GetString("discord-permanent") : Loc.GetString("discord-expires-at", ("date", e.Expires));
            var text = Loc.GetString("discord-departmentban-msg",
                ("username", e.Username),
                ("department", departamentLocName),
                ("expires", expires),
                ("reason", e.Reason));

            payload.Content = text;
            SendDiscordMessage(payload);
*/
        }

/*
        private struct WebhookPayload
        {
            [JsonPropertyName("content")]
            public string Content { get; set; } = "";

            public Dictionary<string, string[]> AllowedMentions { get; set; } =
                new()
                {
                    { "parse", Array.Empty<string>() }
                };

            public WebhookPayload() {}
        }
*/

        private string ResolveRoleName(BanRoleDef role)
        {
            if (_prototypeManager.TryIndex<JobPrototype>(role.RoleId, out var job))
                return job.LocalizedName;

            if (_prototypeManager.TryIndex<AntagPrototype>(role.RoleId, out var antag))
                return Loc.GetString(antag.Name);

            return role.RoleId;
        }

        private static int SeverityToColor(NoteSeverity severity) => severity switch
        {
            NoteSeverity.None => 0x6aa84f,
            NoteSeverity.Minor => 0x45818e,
            NoteSeverity.Medium => 0xf1c232,
            _ => 0xff0000,
        };

        private struct WebhookPayload
        {
            [JsonPropertyName("username")]
            public string Username { get; set; } = "";

            [JsonPropertyName("avatar_url")]
            public string? AvatarUrl { get; set; } = "";

            [JsonPropertyName("embeds")]
            public List<Embed>? Embeds { get; set; } = null;

            [JsonPropertyName("allowed_mentions")]
            public Dictionary<string, string[]> AllowedMentions { get; set; } =
                new()
                {
                    { "parse", Array.Empty<string>() },
                };

            public WebhookPayload()
            {
            }
        }

        // https://discord.com/developers/docs/resources/channel#embed-object-embed-structure
        private struct Embed
        {
            [JsonPropertyName("description")]
            public string Description { get; set; } = "";

            [JsonPropertyName("color")]
            public int Color { get; set; } = 0;

            [JsonPropertyName("footer")]
            public EmbedFooter? Footer { get; set; } = null;

            public Embed()
            {
            }
        }

        // https://discord.com/developers/docs/resources/channel#embed-object-embed-footer-structure
        private struct EmbedFooter
        {
            [JsonPropertyName("text")]
            public string Text { get; set; } = "";

            [JsonPropertyName("icon_url")]
            public string? IconUrl { get; set; }

            public EmbedFooter()
            {
            }
        }

        // https://discord.com/developers/docs/resources/webhook#webhook-object-webhook-structure
        private struct WebhookData
        {
            [JsonPropertyName("guild_id")]
            public string? GuildId { get; set; } = null;

            [JsonPropertyName("channel_id")]
            public string? ChannelId { get; set; } = null;

            public WebhookData()
            {
            }
        }
    }
}
