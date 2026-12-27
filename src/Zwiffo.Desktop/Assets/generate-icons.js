// Run this script to generate PNG icons from the SVG
// Requires: npm install sharp
// Run: node generate-icons.js

const sharp = require('sharp');
const fs = require('fs');

const sizes = [
  { name: 'StoreLogo.png', size: 50 },
  { name: 'Square44x44Logo.png', size: 44 },
  { name: 'Square150x150Logo.png', size: 150 },
  { name: 'Wide310x150Logo.png', size: 310, height: 150 },
  { name: 'SplashScreen.png', size: 620, height: 300 }
];

async function generateIcons() {
  console.log('Generating icons from SVG...');

  for (const { name, size, height } of sizes) {
    const width = size;
    const outputHeight = height || size;

    try {
      await sharp('icon.svg')
        .resize(width, outputHeight, {
          fit: 'cover',
          position: 'center'
        })
        .png()
        .toFile(name);

      console.log(`✓ Generated ${name} (${width}x${outputHeight})`);
    } catch (error) {
      console.error(`✗ Failed to generate ${name}:`, error.message);
    }
  }

  console.log('\nIcon generation complete!');
}

generateIcons().catch(console.error);
