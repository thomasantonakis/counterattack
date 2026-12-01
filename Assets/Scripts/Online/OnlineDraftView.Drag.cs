using System;
using UnityEngine;
namespace CounterAttack.Online
{
    internal sealed class OnlineDraftDragSelection
    {
        internal readonly OnlineDraftView view;
        internal readonly OnlineDraftClient client;
        internal readonly long connection;
        internal readonly bool card,goalkeeper;
        internal readonly int index;
        internal readonly string id;
        internal readonly OnlineDraftClickTarget source;
        internal readonly bool fromPool;
        internal OnlineDraftDragSelection(OnlineDraftView view,OnlineDraftClient client,long connection,OnlineDraftClickTarget source,OnlineDraftCard player)
        {
            this.view=view;this.client=client;this.connection=connection;this.source=source;
            fromPool=source.PoolCard!=null;card=source.card || fromPool;index=source.index;id=player.id;goalkeeper=player.goalkeeper;
        }
    }
    public sealed partial class OnlineDraftView
    {
        private OnlineDraftState rendered;
        private OnlineDraftDragSelection activeDrag;
        private sealed class DragPresentation
        {
            internal RectTransform rect;
            internal Vector2 origin;
            internal Canvas canvas;
            internal bool sorting;
            internal int sortingOrder;
            internal string previewedOffer;
            internal long revision;
        }

        private readonly DragPresentation remoteDrag = new();
        private readonly DragPresentation homeSpectatorDrag = new();
        public PlayerCard freeDraftDragPreview;
        public PlayerCard localPoolDragPreview;
        private double nextDragFrame;

        internal void PublishDragPosition(OnlineDraftDragSelection selection,RectTransform card,Vector2 origin)
        {
            if(Time.unscaledTimeAsDouble<nextDragFrame)return;
            var parent=(RectTransform)card.parent;
            Vector2 offset=card.anchoredPosition-origin;
            int offerIndex=selection.card?selection.index:0;
            if(selection.fromPool)
            {
                // The first card is a fixed shared reference even while the pool table is displayed.
                var anchor=(RectTransform)cards[0].transform;
                parent=(RectTransform)anchor.parent;
                offset=parent.InverseTransformVector(card.position-anchor.position);
                offerIndex=0;
            }
            var size=parent.rect.size;
            if(size.x<=0 || size.y<=0)return;
            nextDragFrame=Time.unscaledTimeAsDouble+1.0/15;
            client.PublishDrag(selection.id,selection.card?0:selection.index,Mathf.Clamp(offset.x/size.x,-2,2),Mathf.Clamp(offset.y/size.y,-2,2),offerIndex);
        }

        private void RenderRemoteDrag(OnlineDraftDragFrame frame) =>
            RenderDrag(frame, client.Team == OnlineTeam.Home ? OnlineTeam.Away : OnlineTeam.Home, remoteDrag, freeDraftDragPreview);

        private void ClearRemoteDrag() => ClearDrag(remoteDrag, freeDraftDragPreview);

        private void RenderSpectatorDrags(Newtonsoft.Json.Linq.JObject publication)
        {
            RenderSpectatorDrag("homeDrag", OnlineTeam.Home, homeSpectatorDrag, localPoolDragPreview);
            RenderSpectatorDrag("awayDrag", OnlineTeam.Away, remoteDrag, freeDraftDragPreview);

            void RenderSpectatorDrag(string key, OnlineTeam team, DragPresentation presentation, PlayerCard preview)
            {
                var frame = publication[key]?.ToObject<OnlineDraftDragFrame>();
                RenderDrag(OnlineDraftClient.IsCurrentDrag(rendered, team, frame) ? frame : null, team, presentation, preview);
            }
        }

        private void RenderDrag(OnlineDraftDragFrame frame, OnlineTeam team, DragPresentation presentation, PlayerCard poolPreview)
        {
            if(rendered==null)return;
            if(frame?.cardId==null){ClearDrag(presentation, poolPreview);return;}
            if(frame.cardId!=null && frame.rosterSlot==0 && rendered.freeSelection && poolPreview!=null)
            {
                localCatalog??=System.Linq.Enumerable.ToDictionary(OnlineDraftCatalog.Load(),card=>card.id);
                if(!localCatalog.TryGetValue(frame.cardId,out var offered) || frame.offerIndex>=cards.Length)return;
                var source=(RectTransform)cards[frame.offerIndex].transform;
                var sourcePanel=(RectTransform)source.parent;
                var preview=(RectTransform)poolPreview.transform;
                if(!poolPreview.gameObject.activeSelf || presentation.previewedOffer!=frame.cardId)
                {
                    PresentPoolDragCard(poolPreview, offered);
                    presentation.previewedOffer=frame.cardId;
                }
                preview.position=source.position+sourcePanel.TransformVector(Vector2.Scale(sourcePanel.rect.size,new Vector2(frame.x,frame.y)));
                presentation.revision=frame.revision;
                return;
            }
            RectTransform target=null;
            if(frame.cardId!=null)
            {
                if(frame.rosterSlot>0)
                {
                    var slots=team == OnlineTeam.Home ? homeSlots : awaySlots;
                    if(frame.rosterSlot<=slots.Length)target=slots[frame.rosterSlot-1].transform as RectTransform;
                }
                else
                {
                    int index=Array.FindIndex(rendered.cards,offer=>offer?.id==frame.cardId);
                    if(index>=0 && index<cards.Length)target=cards[index].transform as RectTransform;
                }
            }
            if(target!=presentation.rect)ClearDrag(presentation, poolPreview);
            if(target==null || target.parent is not RectTransform parent)return;
            if(presentation.rect==null)
            {
                presentation.origin=target.anchoredPosition;
                presentation.canvas=target.GetComponent<Canvas>();
                if(presentation.canvas!=null)
                {
                    presentation.sorting=presentation.canvas.overrideSorting;
                    presentation.sortingOrder=presentation.canvas.sortingOrder;
                    presentation.canvas.overrideSorting=true;
                    presentation.canvas.sortingOrder=Mathf.Max(presentation.sortingOrder,presentation.canvas.rootCanvas.sortingOrder+19);
                }
            }
            presentation.rect=target;
            presentation.revision=frame.revision;
            target.anchoredPosition=presentation.origin+Vector2.Scale(parent.rect.size,new Vector2(frame.x,frame.y));
        }

        internal static void PresentPoolDragCard(PlayerCard preview, OnlineDraftCard candidate)
        {
            preview.UpdatePlayerCard(Player(candidate));
            if (candidate.goalkeeper) preview.playerNameText.text = "GK · " + candidate.name;
            preview.gameObject.SetActive(true);
        }

        private static void ClearDrag(DragPresentation presentation, PlayerCard poolPreview)
        {
            if(presentation.rect!=null)presentation.rect.anchoredPosition=presentation.origin;
            if(presentation.canvas!=null)
            {
                presentation.canvas.sortingOrder=presentation.sortingOrder;
                presentation.canvas.overrideSorting=presentation.sorting;
            }
            presentation.canvas=null;
            presentation.rect=null;
            if(poolPreview!=null)poolPreview.gameObject.SetActive(false);
            presentation.previewedOffer=null;
        }
        internal bool TryBeginDrag(OnlineDraftClickTarget target,out OnlineDraftDragSelection selection)
        {
            selection=null;var s=rendered;
            if(!online || activeDrag!=null || client==null || !client.Connected || client.Pending || s==null || s.phase is not ("pick" or "review"))return false;
            OnlineDraftCard player;
            if(target.PoolCard!=null)
            {
                if(!CanBrowsePool() || !System.Array.Exists(s.available,id=>id==target.PoolCard.id))return false;
                player=target.PoolCard;
            }
            else if(target.card)
            {
                if(!CanPick(s) || s.freeSelection || target.index<0 || target.index>=s.cards.Length || s.cards[target.index]==null)return false;
                player=s.cards[target.index];
            }
            else
            {
                var roster=OwnRoster(s);
                if(target.team!=client.Team || target.index<1 || target.index>roster.Length || roster[target.index-1]==null)return false;
                player=roster[target.index-1];
            }
            nextDragFrame=0;
            selection=activeDrag=new OnlineDraftDragSelection(this,client,s.connectionRevision,target,player);selected=null;selectedSlot=0;Render();return true;
        }
        internal bool DragIsCurrent(OnlineDraftDragSelection selection)
        {
            var s=rendered;
            if(selection==null || !ReferenceEquals(activeDrag,selection) || selection.view!=this || !ReferenceEquals(selection.client,client)
                || client==null || !client.Connected || client.Pending || s==null || s.connectionRevision!=selection.connection || s.phase is not ("pick" or "review"))return false;
            if(selection.card)
            {
                if(!CanPick(s))return false;
                if(selection.fromPool)return s.freeSelection && selection.goalkeeper==(s.selection=="goalkeepers")
                    && System.Array.Exists(s.available,id=>id==selection.id);
                return !s.freeSelection && selection.index>=0 && selection.index<s.cards.Length && s.cards[selection.index]?.id==selection.id;
            }
            var roster=client.Team==OnlineTeam.Home?s.home:s.away;
            return selection.index>=1 && selection.index<=roster.Length && roster[selection.index-1]?.id==selection.id;
        }
        internal bool CompleteDrag(OnlineDraftDragSelection selection,OnlineTeam team,int slot)
        {
            bool canDrop=CanDrop(selection,team,slot);
            if(ReferenceEquals(activeDrag,selection)){activeDrag=null;client?.PublishDrag(null,0,0,0);}
            if(!canDrop){RefreshAfterDrag();return false;}
            bool sent=selection.card?client.Request(OnlineDraftIntent.Pick,selection.id,slot)
                :client.Request(OnlineDraftIntent.Swap,null,selection.index,slot);
            if(!sent)RefreshAfterDrag();return sent;
        }
        internal bool CanDrop(OnlineDraftDragSelection selection,OnlineTeam team,int slot)
        {
            if(!DragIsCurrent(selection) || team!=client.Team || slot<1 || slot>OwnRoster(rendered).Length)return false;
            if(selection.fromPool)return CanPlacePoolCard(rendered,team,slot,selection.id);
            return GoalkeeperSlot(slot)==selection.goalkeeper && (selection.card || slot!=selection.index);
        }

        internal void CompletePoolReturn(OnlineDraftDragSelection selection)
        {
            bool canReturn = DragIsCurrent(selection) && !selection.card && rendered.repeatable
                && IsPoolOpen(rendered) && selection.goalkeeper == (rendered.selection == "goalkeepers");
            if (!canReturn)
            {
                CancelDrag(selection);
                return;
            }
            activeDrag = null;
            client.PublishDrag(null, 0, 0, 0);
            if (!client.Request(OnlineDraftIntent.ReturnToPool, selection.id, selection.index)) RefreshAfterDrag();
        }

        private void InvalidateLocalDrag()
        {
            if(activeDrag==null)return;
            activeDrag.source.Restore();
            activeDrag=null;
            client?.PublishDrag(null,0,0,0);
        }
        internal void CancelDrag(OnlineDraftDragSelection selection)
        {if(!ReferenceEquals(activeDrag,selection))return;activeDrag=null;client?.PublishDrag(null,0,0,0);RefreshAfterDrag();}
        private static bool GoalkeeperSlot(int slot)=>slot is 1 or 12;
        private void RefreshAfterDrag()
        {if(isActiveAndEnabled && source!=null && sourceUi!=null && actionButton!=null)Render();}
    }
}
