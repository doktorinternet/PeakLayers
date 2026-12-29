using System.Collections.Generic;
using ExitGames.Client.Photon;
using Photon.Pun;
using Photon.Realtime;
using PhotonPlayer = Photon.Realtime.Player;

namespace PeakLayers
{
    /// <summary>
    /// Shares layers through a Photon player property, which the server hands to late joiners. Players without the mod
    /// ignore it. Loading ends in the first room, so there it is sent just after joining, and later as part of joining.
    ///
    /// Everything about sharing lives in this folder. The rest of the mod only calls <see cref="Start"/> and
    /// <see cref="RemoteLook"/>, and the local player's own look never depends on either.
    /// </summary>
    internal sealed class LayerSync : IInRoomCallbacks, IMatchmakingCallbacks
    {
        private const string Key = "PeakLayers";

        private static LayerSync _instance;

        private static readonly Dictionary<byte[], Look> Decoded = new Dictionary<byte[], Look>();

        public static void Start()
        {
            if (_instance != null) return;
            _instance = new LayerSync();
            PhotonNetwork.AddCallbackTarget(_instance);
            LocalLayers.Committed += () => Plugin.Guard("send layers", Publish);
            Publish();
        }

        private static void Publish()
        {
            if (LocalLayers.Look == null) return;
            // Only our own key: sending the whole table could overwrite newer values from the game or other mods.
            PhotonNetwork.LocalPlayer.SetCustomProperties(new Hashtable { { Key, LayerCodec.Encode(LocalLayers.Look) } });
        }

        /// <summary>What another player wears, or null if they have sent nothing usable.</summary>
        public static Look RemoteLook(PhotonPlayer player)
        {
            if (!player.CustomProperties.TryGetValue(Key, out object value) || !(value is byte[] data)) return null;

            // Keyed by array instance; Photon stores a new array for every update.
            if (!Decoded.TryGetValue(data, out Look look))
            {
                look = LayerCodec.Decode(data);
                if (look == null) Plugin.Log.LogWarning($"Ignoring unreadable layers from player #{player.ActorNumber}");
                Decoded[data] = look;
            }
            return look;
        }

        // The game redraws when its own cosmetic data arrives. Redrawing on ours too means order never matters.
        public void OnPlayerPropertiesUpdate(PhotonPlayer target, Hashtable changed)
        {
            if (target.IsLocal || !changed.ContainsKey(Key)) return;
            Plugin.Log.LogInfo($"Received layers for player #{target.ActorNumber}");
            LayerRig.RebuildFor(target);
        }

        public void OnJoinedRoom()
        {
            Decoded.Clear();
            // Normally already sent with the join; this covers changes made while the join was in flight.
            Plugin.Guard("send layers", Publish);
        }

        public void OnLeftRoom() { Decoded.Clear(); }

        public void OnPlayerEnteredRoom(PhotonPlayer newPlayer) { }
        public void OnPlayerLeftRoom(PhotonPlayer otherPlayer) { }
        public void OnRoomPropertiesUpdate(Hashtable changed) { }
        public void OnMasterClientSwitched(PhotonPlayer newMaster) { }
        public void OnFriendListUpdate(List<FriendInfo> friends) { }
        public void OnCreatedRoom() { }
        public void OnCreateRoomFailed(short code, string message) { }
        public void OnJoinRoomFailed(short code, string message) { }
        public void OnJoinRandomFailed(short code, string message) { }
    }
}
