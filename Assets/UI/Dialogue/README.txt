DialogueBody.png: standalone 9-slice dialogue body. Created with built-in image_gen using the existing UI atlas as the edit target, then trimmed to transparent bounds.
Prompt: Extract the large navy pixel-art dialogue panel; remove the attached upper-left name tab; reconstruct the continuous top border; preserve the silver/lavender bevel, navy fill and subtle sheen; no text/icons; true transparent outer background.
DialogueName.png: separate existing cyan-accent name frame extracted from the atlas. 9-slice borders retain corners when resized.
GameUISkin creates the name panel independently. DialogueManager measures each speaker name, adds 76 UI units of padding and clamps the width to 180..620. Empty speaker narration hides the name frame.
