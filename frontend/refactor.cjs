const fs = require('fs');
const path = require('path');

const srcDir = path.join(__dirname, 'src');

function walk(dir) {
    let results = [];
    const list = fs.readdirSync(dir);
    list.forEach(file => {
        let filePath = path.join(dir, file);
        const stat = fs.statSync(filePath);
        if (stat && stat.isDirectory()) {
            results = results.concat(walk(filePath));
        } else if (filePath.endsWith('.tsx') || filePath.endsWith('.ts')) {
            results.push(filePath);
        }
    });
    return results;
}

const files = walk(srcDir);

// Map of inline style properties to utility class names
const utilityMap = {
    "display: 'flex'": "u-flex",
    "alignItems: 'center'": "u-items-center",
    "alignItems: 'start'": "u-items-start",
    "justifyContent: 'center'": "u-justify-center",
    "justifyContent: 'space-between'": "u-justify-between",
    "flexWrap: 'wrap'": "u-flex-wrap",
    "gap: 'var(--space-xs)'": "u-gap-xs",
    "gap: 'var(--space-sm)'": "u-gap-sm",
    "gap: 'var(--space-md)'": "u-gap-md",
    "gap: 'var(--space-lg)'": "u-gap-lg",
    "gap: 6": "u-gap-1",
    "gap: 8": "u-gap-2",
    "gap: 12": "u-gap-3",
    "gap: 16": "u-gap-4",
    "flex: 1": "u-flex-1",
    "flex: 2": "u-flex-2",
    "width: '100%'": "u-w-full",
    "height: '100%'": "u-h-full",
    "margin: 0": "u-m-0",
    "margin: '0 auto'": "u-mx-auto",
    "marginTop: 'var(--space-xs)'": "u-mt-xs",
    "marginTop: 'var(--space-sm)'": "u-mt-sm",
    "marginTop: 'var(--space-md)'": "u-mt-md",
    "marginTop: 'var(--space-lg)'": "u-mt-lg",
    "marginTop: 4": "u-mt-1",
    "marginTop: 8": "u-mt-2",
    "marginTop: 12": "u-mt-3",
    "marginTop: 16": "u-mt-4",
    "marginBottom: 'var(--space-xs)'": "u-mb-xs",
    "marginBottom: 'var(--space-sm)'": "u-mb-sm",
    "marginBottom: 'var(--space-md)'": "u-mb-md",
    "marginBottom: 'var(--space-lg)'": "u-mb-lg",
    "marginBottom: 4": "u-mb-1",
    "marginBottom: 8": "u-mb-2",
    "marginBottom: 12": "u-mb-3",
    "marginBottom: 15": "u-mb-4",
    "marginBottom: 16": "u-mb-4",
    "marginBottom: 20": "u-mb-5",
    "marginRight: 'var(--space-sm)'": "u-mr-sm",
    "marginRight: 4": "u-mr-1",
    "marginRight: 8": "u-mr-2",
    "padding: 'var(--space-sm)'": "u-p-sm",
    "padding: 'var(--space-md)'": "u-p-md",
    "padding: 'var(--space-lg)'": "u-p-lg",
    "paddingBottom: 16": "u-pb-4",
    "textAlign: 'center'": "u-text-center",
    "textAlign: 'right'": "u-text-right",
    "fontWeight: 'bold'": "u-font-bold",
    "fontWeight: '600'": "u-font-semibold",
    "fontWeight: '500'": "u-font-medium",
    "fontSize: '0.75rem'": "u-text-xs",
    "fontSize: '0.8rem'": "u-text-sm",
    "fontSize: '0.85rem'": "u-text-sm",
    "fontSize: '0.9rem'": "u-text-base",
    "fontSize: '1rem'": "u-text-base",
    "fontSize: '1.2rem'": "u-text-lg",
    "fontSize: '1.5rem'": "u-text-xl",
    "fontSize: '2rem'": "u-text-2xl",
    "fontSize: '3rem'": "u-text-3xl",
    "color: 'var(--text-primary)'": "u-text-primary",
    "color: 'var(--text-secondary)'": "u-text-secondary",
    "color: 'var(--text-tertiary)'": "u-text-tertiary",
    "color: 'var(--accent-primary)'": "u-text-accent",
    "color: 'var(--accent-success)'": "u-text-success",
    "color: 'var(--accent-danger)'": "u-text-danger",
    "color: 'var(--warning)'": "u-text-warning"
};

let replacedCount = 0;
let partiallyReplacedCount = 0;

for (const file of files) {
    let content = fs.readFileSync(file, 'utf8');
    let original = content;

    // Pattern for matching style tags. E.g. style={{ marginTop: 16, display: 'flex' }}
    // We capture what's inside the braces, and whether there's a className before it.
    
    // To handle className properly, let's do a trick: we will just add the classes to the existing className, or add a className if it doesn't exist.
    // However, regex for this is messy. 
    // Simpler: Just generate ` className="..." style={{...}} ` and let the developer fix duplicate classNames manually or use a second pass.
    // Wait, replacing `style={{ display: 'flex' }}` with `className="u-flex"` directly if it perfectly maps.
    
    const styleRegex = /style=\{\{([^}]+)\}\}/g;
    
    content = content.replace(styleRegex, (match, innerProps) => {
        let props = innerProps.split(',').map(s => s.trim()).filter(Boolean);
        let leftOvers = [];
        let classes = [];

        for (let p of props) {
            let mapped = utilityMap[p];
            if (mapped) {
                classes.push(mapped);
            } else {
                leftOvers.push(p);
            }
        }

        if (classes.length > 0) {
            let classString = classes.join(' ');
            
            if (leftOvers.length === 0) {
                replacedCount++;
                return `className="${classString}"`;
            } else {
                partiallyReplacedCount++;
                return `className="${classString}" style={{ ${leftOvers.join(', ')} }}`;
            }
        }

        return match;
    });
    
    // Quick pass to merge adjacent classNames: `className="glass-card" className="u-p-md"` -> `className="glass-card u-p-md"`
    content = content.replace(/className="([^"]+)"\s+className="([^"]+)"/g, 'className="$1 $2"');
    content = content.replace(/className=\{([^}]+)\}\s+className="([^"]+)"/g, 'className={`$1 $2`}');

    if (content !== original) {
        fs.writeFileSync(file, content, 'utf8');
    }
}

console.log(`Replaced fully: ${replacedCount}`);
console.log(`Replaced partially: ${partiallyReplacedCount}`);

// Generate utility css to append
let cssOut = "\n/* --- UTILITY CLASSES --- */\n";
let generated = new Set();
for (let key in utilityMap) {
    let cls = utilityMap[key];
    if (generated.has(cls)) continue;
    generated.add(cls);
    
    let prop = key.split(':')[0].replace(/([A-Z])/g, "-$1").toLowerCase();
    let val = key.split(':')[1].trim().replace(/'/g, "");
    
    // fixes
    if (prop === 'font-size' && cls.includes('u-text-')) prop = 'font-size';
    
    cssOut += `.${cls} { ${prop}: ${val} !important; }\n`;
}

fs.appendFileSync(path.join(srcDir, 'index.css'), cssOut);
console.log('Appended classes to index.css');
