"""Rebuilds the FarmConnect knowledge-base PDFs.  Run:  python tools/make_guides.py   (needs: pip install reportlab)
Edit the questions and answers below, run again, then restart the app."""
import os
from xml.sax.saxutils import escape
from reportlab.lib.pagesizes import A4
from reportlab.lib.styles import ParagraphStyle
from reportlab.platypus import SimpleDocTemplate, Paragraph, Spacer, KeepTogether
from reportlab.lib.colors import HexColor

GUIDES = {
"Farmer_Guide": [
 ("How do I register as a farmer?", "Open Register, choose the Farmer role, enter your name, mobile number, location and email, create a password, then review and submit."),
 ("What password do I need?", "Use at least 8 characters with a capital letter, a small letter, a number and a symbol. After 5 wrong logins the account is locked for 15 minutes."),
 ("How do I create a produce listing?", "Sign in as a farmer, open My Listings and choose Add produce. Fill in the produce, variety, grade, quantity, unit, minimum order, price, harvest date and location. A photo is optional. Save to publish the listing."),
 ("How do I edit or deactivate a listing?", "Open My Listings. You can edit a listing, deactivate it so buyers cannot order it, and keep track of the remaining stock."),
 ("How do I accept or reject an order?", "Open Orders Received. A new order shows as Placed. You can Accept or Reject it. An accepted order can later be marked Completed or Cancelled."),
 ("How do I see my earnings?", "Open Earnings. Choose daily, weekly, monthly or a custom date range. Only completed orders are counted. Add selling costs to see net proceeds. Net proceeds is not the same as farm profit."),
],
"Buyer_Guide": [
 ("How do I browse produce?", "Open Marketplace. Search by produce name and filter by grade, location or price. You can sort by price or newest."),
 ("How do I place an order?", "In Marketplace open a listing, choose a quantity and place the order. The quantity must be at least the minimum order and not more than the available stock."),
 ("Can I cancel my order?", "A buyer can cancel an order only while it is still Placed, before the farmer accepts it. Open My Orders to cancel."),
 ("How do I check my order status?", "Open My Orders. Each order shows a timeline with its current status."),
 ("Can I pay online?", "No. FarmConnect has no online payment yet."),
],
"Selling_Policies": [
 ("What is the minimum order quantity?", "There is no single minimum for the whole platform. Each farmer sets a minimum order quantity on each listing, and an order below it is rejected. The listing shows the minimum."),
 ("What are the produce grades?", "A listing is marked Grade A, B or C. The farmer chooses the grade when creating the listing."),
 ("What happens to stock when an order is placed?", "Stock is reserved when an order is placed. It is returned if the order is rejected or cancelled, and counted as sold when the order is completed."),
 ("Can the price change after I order?", "No. The agreed price per unit is saved with the order, so a later price change does not affect it."),
],
"Bidding_Guide": [
 # Replace this with your real M3 rules (how to submit, accept and reject a bid), then run this script again.
 ("What is bidding mode and how does bidding work?", "Bidding mode is an optional FarmConnect mode that is controlled by a feature flag. The detailed rules for submitting, accepting and rejecting bids are not yet written in this guide. Please ask the FarmConnect admin."),
],
"Logistics_FAQ": [
 ("How is delivery booked?", "After an order is placed, FarmConnect books transport automatically. It picks an active partner that covers the pickup and delivery places, has enough capacity and has the lowest rate."),
 ("How can I check or track my logistics booking?", "Open Orders or My Orders. The order shows its transport status and partner."),
 ("What does Pending Assignment mean?", "No partner matched the route or load automatically. The admin can assign a partner or run the matching again."),
 ("How is the transport cost estimated?", "The estimate is the weight in kg multiplied by the partner rate per kg. The partners are demo records and no real vehicle is dispatched."),
 ("What happens to delivery if an order is cancelled?", "A rejected or cancelled order also cancels its transport booking."),
],
"Price_History_Guide": [
 ("Where can I see price history?", "Sign in and open Price History. Choose a produce, market and dates. It shows minimum, maximum and modal prices with the source and unit."),
 ("What is the modal price?", "The modal price is the typical price recorded for that day in a market."),
 ("How does the AI market recommendation work?", "The AI Market Advisor compares past prices in each market. It uses the 7-day and 30-day averages, the price trend and the estimated transport cost, then suggests the market that may leave you the most money."),
 ("What does rising, falling or steady mean?", "The last 7 days are compared with the 7 days before. More than 3 percent higher is rising, more than 3 percent lower is falling, otherwise steady."),
 ("What does data quality mean?", "It shows how many recent price records were used and how fresh they are. It is not a promise of profit."),
 ("Is the recommended price guaranteed?", "No. Recommendations are estimates from past records. Check the current market price before travelling. Demo prices are sample data, not live prices."),
 ("Who can save a recommendation?", "Only a signed-in farmer can save advice, and only after confirming. Saving never places an order or sells anything."),
],
}

def build(folder):
    os.makedirs(folder, exist_ok=True)
    green, ink = HexColor("#234B36"), HexColor("#26332B")
    title = ParagraphStyle("t", fontName="Times-Bold", fontSize=24, leading=28, textColor=green, spaceAfter=14)
    q = ParagraphStyle("q", fontName="Helvetica-Bold", fontSize=12, leading=16, textColor=green, spaceAfter=3)
    a = ParagraphStyle("a", fontName="Helvetica", fontSize=11, leading=15, textColor=ink, spaceAfter=12)
    for name, items in GUIDES.items():
        doc = SimpleDocTemplate(os.path.join(folder, name + ".pdf"), pagesize=A4, title="FarmConnect " + name.replace("_", " "), author="FarmConnect")
        story = [Paragraph("FarmConnect " + name.replace("_", " "), title), Spacer(1, 4)]
        story += [KeepTogether([Paragraph("Q: " + escape(x), q), Paragraph("A: " + escape(y), a)]) for x, y in items]
        doc.build(story)
        print("built", name + ".pdf")

if __name__ == "__main__":
    here = os.path.dirname(os.path.abspath(__file__))
    build(os.path.join(here, "..", "AI", "KnowledgeBase"))
