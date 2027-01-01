"""Draws the numbers of the license plate, white on black, for paint_van.py. 1967 is the year of the famous film of Bigfoot.

Run from the repository root, with Python and Pillow: python ArtSource/Van/draw_plate.py
"""
from PIL import Image, ImageDraw, ImageFont

plate = Image.new("L", (230, 110))
font = ImageFont.truetype("Assets/Fonts/LilitaOne-Regular.ttf", 74)
ImageDraw.Draw(plate).text((115, 52), "19·67", 255, font, "mm")
plate.save("ArtSource/Van/plate.png")
