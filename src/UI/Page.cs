using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewValley;
using StardewValley.Menus;
using ValleyExchange.Core;

namespace ValleyExchange;

internal enum Tab { Market, News, Contracts, Firms, Company, Works, Club, Saga, Family, Neighbors }

/// <summary>One tab. Draws itself and tells the menu where you can click as it goes.</summary>
internal abstract class Page
{
    protected readonly UI.ExchangeMenu Menu;
    protected Exchange Exchange => this.Menu.Exchange;
    protected Market Market => this.Menu.Exchange.Market;
    protected MarketState State => this.Market.State;
    protected Page(UI.ExchangeMenu menu) { this.Menu = menu; }
    public abstract void Draw(SpriteBatch b, Rectangle area, Point mouse);
    public virtual void Scroll(int rows) { }
}
