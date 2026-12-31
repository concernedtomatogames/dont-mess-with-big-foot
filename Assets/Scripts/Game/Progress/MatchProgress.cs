using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// Takes the photos of the van to the albums of whoever took them, and at the end of the match the best ones to the wall
    /// of the host.
    /// </summary>
    [RequireComponent(typeof(ProofMeter), typeof(MatchFlow))]
    public sealed class MatchProgress : NetworkBehaviour
    {
        // Several photos usually arrive together, and saving writes to the disk.
        const float SavesAfter = 1f;
        const float NewsStays = 4f;

        readonly NetworkVariable<ulong> match = new();
        readonly Queue<string> news = new();
        ProofMeter meter;
        MatchFlow flow;
        float savesAt = float.PositiveInfinity;
        float nextNews;
        bool isNewsOver;
        bool isWallDone;

        /// <summary>A number that is different in every match.</summary>
        public ulong Match => match.Value;

        void Awake()
        {
            meter = GetComponent<ProofMeter>();
            flow = GetComponent<MatchFlow>();
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                match.Value = BitConverter.ToUInt64(Guid.NewGuid().ToByteArray(), 0);
            }

            meter.Banked += OnBanked;
        }

        public override void OnNetworkDespawn()
        {
            meter.Banked -= OnBanked;
            Save();
        }

        void OnBanked(PhotoInfo photo)
        {
            foreach (AlbumNews one in Progress.Player.Bank(ToAlbum(photo), NetworkManager.LocalClientId))
            {
                AlbumPhoto[] photos = Progress.Player.PhotosOf(one.Album);
                int there = photos.Length - Array.FindAll(photos, place => place == null).Length;
                news.Enqueue(GameText.Of(one, there, photos.Length));
                savesAt = Time.time + SavesAfter;
            }
        }

        BankedPhoto ToAlbum(in PhotoInfo photo) => new()
        {
            Match = Match,
            Id = photo.Id,
            Author = photo.Author,
            Activity = photo.Activity,
            ShowsBigFoot = photo.ShowsBigFoot,
            Bullseye = photo.IsBullseye,
            Night = photo.IsNight,
            Points = photo.Points,
            Stars = photo.Stars,
        };

        void Update()
        {
            if (!IsSpawned)
            {
                return;
            }

            if (Time.time >= savesAt)
            {
                Save();
            }

            if (flow.IsOver && !isNewsOver)
            {
                // It would cover the newspaper and the studio, where the albums show it anyway.
                isNewsOver = true;
                news.Clear();
                if (Caption.Current != null)
                {
                    Caption.Current.Show("", 0f);
                }
            }

            if (!isNewsOver && news.Count > 0 && Time.time >= nextNews && Caption.Current != null && Caption.Current.Text == "")
            {
                nextNews = Time.time + NewsStays;
                Caption.Current.Show(news.Dequeue(), NewsStays);
            }

            if (IsServer && flow.IsOver && !isWallDone)
            {
                isWallDone = true;
                CoverTheWall();
            }
        }

        // The image of a photo that was banked in the last second may not be there yet. The best one already had time.
        void CoverTheWall()
        {
            for (int i = 0; i < meter.Count; i++)
            {
                PhotoInfo photo = meter[i];
                if (PhotoAlbum.Images.TryGetValue(photo.Id, out byte[] image))
                {
                    Progress.Group.Hang(ToAlbum(photo), FrontPage.Current.SlotOf(photo.Author).ToString(), image);
                }
            }

            if (!Progress.Group.Save())
            {
                Debug.LogWarning("The photo wall could not be saved: " + Progress.Group.State);
            }
        }

        void Save()
        {
            if (float.IsPositiveInfinity(savesAt))
            {
                return;
            }

            savesAt = float.PositiveInfinity;
            if (!Progress.Player.Save())
            {
                Debug.LogWarning("The albums could not be saved: " + Progress.Player.State);
            }
        }
    }
}
