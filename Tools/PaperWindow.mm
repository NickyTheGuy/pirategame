// Paper belongs to the player's own window, including AppKit's fullscreen snapshots.
#import <AppKit/AppKit.h>
#import <QuartzCore/QuartzCore.h>
#import <objc/runtime.h>
#include <vector>

static const CGFloat Rim = 8, Corner = 4;
static const NSWindowButton Kinds[] = {NSWindowCloseButton, NSWindowMiniaturizeButton, NSWindowZoomButton};

// Vary the nib and the centreline separately so each circle is drawn by hand.
static NSBezierPath *Stroke(NSPoint centre, CGFloat radius, NSInteger i, CGFloat pressure) {
    NSBezierPath *path = [NSBezierPath bezierPath];
    for (int j = 0; j < 72; ++j) {
        CGFloat a = 2*M_PI*j/72, phase = 2.1*i;
        CGFloat width = .49 + .17*sin(a+phase) + .08*cos(3*a-1);
        CGFloat r = radius + .16*sin(2*a+phase) + .10*cos(3*a-phase) + .056*sin(7*a+phase) + pressure*width;
        NSPoint p = NSMakePoint(centre.x + cos(a)*r, centre.y + sin(a)*r);
        if (j) [path lineToPoint:p]; else [path moveToPoint:p];
    }
    [path closePath];
    return path;
}

// Leave short, uneven fibres where the sheet was cut. Inset paths share
// the silhouette's samples so the black hairline and top lip track the tear.
static NSBezierPath *CutEdge(NSRect bounds, CGFloat inset, bool outside) {
    NSRect rect = NSInsetRect(bounds,inset,inset);
    CGFloat radius = outside ? Corner-inset : 0;
    NSPoint corners[] = {rect.origin, {NSMaxX(rect),NSMinY(rect)},
        {NSMaxX(rect),NSMaxY(rect)}, {NSMinX(rect),NSMaxY(rect)}};
    NSBezierPath *path = [NSBezierPath bezierPath];
    [path moveToPoint:NSMakePoint(NSMinX(rect)+radius,NSMinY(rect))];
    for (int i=0; i<4; i++) {
        NSPoint a = corners[i], b = corners[(i+1)%4];
        CGFloat length = hypot(b.x-a.x,b.y-a.y);
        if (length < 1) continue;
        CGFloat dx = (b.x-a.x)/length, dy = (b.y-a.y)/length;
        CGFloat drift = 0;
        uint32_t seed = (outside ? 9733 : 317)+i*1129;
        for (CGFloat t=radius+.5; t<length-radius; t+=.5) {
            seed = seed*1664525u + 1013904223u;
            CGFloat fibre = (seed>>24)/255.-.5;
            drift = .84*drift + .30*fibre;
            CGFloat offset = drift + fibre*.61;
            if (outside) offset = MAX(0,.27+.86*offset);
            else if (i==2) offset = MAX(0,.34+offset);
            [path lineToPoint:NSMakePoint(a.x+dx*t-dy*offset,a.y+dy*t+dx*offset)];
        }
        if (!outside) { [path lineToPoint:b]; continue; }
        // Turn the fibres over a roughly four-point shoulder. Each corner
        // has its own torn profile, independent of the length of its sides.
        seed = 7141+i*511;
        for (int j=0; j<=14; ++j) {
            seed = seed*1664525u + 1013904223u;
            CGFloat t = j/14., s = 1-t;
            CGFloat tuft = (seed>>24)/255.-.5;
            CGFloat fray = .26+.65*tuft+.21*sin(j*.82+i);
            CGFloat along = MAX(0,radius*s*s + s*fray);
            CGFloat across = MAX(0,radius*t*t + t*fray);
            [path lineToPoint:NSMakePoint(b.x-dx*along-dy*across,b.y-dy*along+dx*across)];
        }
    }
    [path closePath];
    path.lineJoinStyle = NSLineJoinStyleRound;
    return path;
}

// Paint each wash once. Its footprint stays fixed as the pigment appears.
// The tide line pools just inside an irregular, slightly overfilled edge.
static NSImage *Watercolour(int i, CGFloat radius) {
    static const int pigment[][3] = {{212,42,19},{242,145,6},{16,128,83}};
    const CGFloat span = 2*radius+4;
    const int size = (int)ceil(4*span);
    NSBitmapImageRep *rep = [[NSBitmapImageRep alloc] initWithBitmapDataPlanes:nil
        pixelsWide:size pixelsHigh:size bitsPerSample:8 samplesPerPixel:4 hasAlpha:YES
        isPlanar:NO colorSpaceName:NSCalibratedRGBColorSpace
        bitmapFormat:NSBitmapFormatAlphaNonpremultiplied bytesPerRow:4*size bitsPerPixel:32];
    uint32_t seed = 1127+i;
    for (int y=0; y<size; y++) for (int x=0; x<size; x++) {
        CGFloat u = span*((x+.5)/size-.5), v = span*((y+.5)/size-.5);
        seed = seed*1664525u + 1013904223u;
        CGFloat grain = (seed>>24)/255.-.5;
        CGFloat a = atan2(v,u)+2.3*i;
        CGFloat edge = radius+.1+.47*sin(3*a)+.28*cos(5*a+.8)+.13*sin(11*a)+.33*grain;
        CGFloat d = edge-hypot(u,v);
        CGFloat pool = exp(-4*(d-.64)*(d-.64));
        CGFloat bloom = .12*sin(.61*u+.34*v+i)+.10*cos(.76*v-2*i)+.055*sin(1.52*u-1.09*v);
        CGFloat density = .62+bloom+.24*pool+.32*grain;
        CGFloat coverage = fmin(1,fmax(0,.57+d*1.45));
        unsigned char *pixel = rep.bitmapData+4*(y*size+x);
        for (int k=0; k<3; k++) pixel[k] = pigment[i][k]*(1-.18*pool+.09*grain);
        pixel[3] = 255*coverage*fmin(.94,density);
    }
    rep.size = NSMakeSize(span,span);
    NSImage *wash = [[NSImage alloc] initWithSize:rep.size];
    [wash addRepresentation:rep];
    return wash;
}

static void UpdateTitleShadow();

@interface PGPaper : NSView {
    NSRect circles[3];
    NSRect positions[3];
    NSImage *pigments[3];
    NSBezierPath *tear, *outline, *lip;
    CAShapeLayer *silhouette;
    NSSize sheetSize;
    CGFloat sheetScale;
    CGFloat titleHeight, wash, target;
    BOOL titleOnly;
    NSTimer *timer;
    CFTimeInterval previous;
}
@property(nonatomic, strong) NSImage *paper;
- (void)measure:(NSWindow *)w;
- (void)fit;
- (void)fitTitle:(NSWindow *)window;
@end

@implementation PGPaper

- (void)measure:(NSWindow *)w {
    // Save the actual system metrics before removing the rounded title bar.
    titleHeight = NSHeight(w.frame)-NSMaxY(w.contentLayoutRect);
    for (int i=0; i<3; ++i) {
        NSButton *button = [w standardWindowButton:Kinds[i]];
        positions[i] = NSOffsetRect([button convertRect:button.bounds toView:nil],0,-NSHeight(w.frame));
        pigments[i] = Watercolour(i,NSWidth(positions[i])/2);
        NSButton *control = [[NSButton alloc] initWithFrame:NSZeroRect];
        control.transparent = YES;
        control.accessibilityLabel = button.accessibilityLabel;
        control.target = w;
        control.action = i==0 ? @selector(performClose:) : i==1 ? @selector(performMiniaturize:) : @selector(toggleFullScreen:);
        [self addSubview:control];
    }
}

- (NSView *)hitTest:(NSPoint)point {
    if (titleOnly || self.hidden || point.y < NSMaxY(self.frame)-titleHeight) return nil;
    return [super hitTest:point];
}

- (BOOL)acceptsFirstMouse:(NSEvent *)event { return YES; }
- (BOOL)mouseDownCanMoveWindow { return YES; }
- (void)mouseDown:(NSEvent *)event {
    if (event.clickCount==2) [self.window zoom:self];
    // Fallback for a player view that cannot opt out of background dragging.
    else if (!self.window.movableByWindowBackground) [self.window performWindowDragWithEvent:event];
}

- (void)fade:(CGFloat)value {
    target = value;
    if (timer) return;
    previous = CACurrentMediaTime();
    timer = [NSTimer timerWithTimeInterval:1./60 target:self selector:@selector(spread:) userInfo:nil repeats:YES];
    [NSRunLoop.mainRunLoop addTimer:timer forMode:NSRunLoopCommonModes];
}

- (void)spread:(NSTimer *)tick {
    CFTimeInterval now = CACurrentMediaTime();
    CGFloat delta = (now-previous)/(target ? .26 : .32);
    previous = now;
    wash = target ? MIN(1,wash+delta) : MAX(0,wash-delta);
    for (int i=0; i<3; ++i) [self setNeedsDisplayInRect:NSInsetRect(circles[i],-2,-2)];
    if (wash == target) { [timer invalidate]; timer = nil; }
}

- (void)mouseEntered:(NSEvent *)event { [self fade:1]; }
- (void)mouseExited:(NSEvent *)event { [self fade:0]; }

- (void)prepareEdges {
    NSRect b = self.bounds;
    CGFloat scale = self.window.backingScaleFactor;
    if (NSEqualSizes(sheetSize,b.size) && sheetScale==scale) return;
    sheetSize = b.size;
    sheetScale = scale;
    tear = CutEdge(NSMakeRect(Rim,Rim,NSWidth(b)-2*Rim,NSHeight(b)-titleHeight-Rim),0,false);
    NSBezierPath *rim = CutEdge(b,1,true);
    outline = [NSBezierPath bezierPathWithRect:b];
    [outline appendBezierPath:rim];
    outline.windingRule = NSWindingRuleEvenOdd;
    lip = [rim copy];
    [lip appendBezierPath:CutEdge(b,1+1/scale,true)];
    lip.windingRule = NSWindingRuleEvenOdd;
    silhouette = [CAShapeLayer layer];
    silhouette.frame = b;
    silhouette.contentsScale = scale;
    NSBezierPath *edge = CutEdge(b,0,true);
    if (@available(macOS 14.0, *)) silhouette.path = edge.CGPath;
    else {
        // Older AppKit lacks the CGPath accessor. CutEdge is a closed polyline.
        CGMutablePathRef mask = CGPathCreateMutable();
        for (NSInteger i=0; i<edge.elementCount; ++i) {
            NSPoint p[3];
            NSBezierPathElement element = [edge elementAtIndex:i associatedPoints:p];
            if (element == NSBezierPathElementMoveTo) CGPathMoveToPoint(mask,nil,p[0].x,p[0].y);
            if (element == NSBezierPathElementLineTo) CGPathAddLineToPoint(mask,nil,p[0].x,p[0].y);
        }
        CGPathCloseSubpath(mask);
        silhouette.path = mask;
        CGPathRelease(mask);
    }
    self.needsDisplay = YES;
}

- (void)drawEdges:(NSRect)b {
    [[NSColor colorWithWhite:0 alpha:.10] setFill];
    [outline fill];

    // Follow the same arc one backing pixel inside the border, fading as
    // the surface turns away from the light at the sides.
    CGFloat pixel = 1.0/self.window.backingScaleFactor;
    NSGradient *light = [[NSGradient alloc] initWithStartingColor:[NSColor colorWithWhite:1 alpha:0]
        endingColor:[NSColor colorWithWhite:1 alpha:.68]];
    [NSGraphicsContext saveGraphicsState];
    [lip addClip];
    [light drawFromPoint:NSMakePoint(0,NSMaxY(b)-Corner) toPoint:NSMakePoint(0,NSMaxY(b)-1-pixel)
        options:NSGradientDrawsAfterEndingLocation];
    [NSGraphicsContext restoreGraphicsState];
}

- (void)drawCircle:(int)i {
    NSRect rect = circles[i];
    if (NSIsEmptyRect(rect)) return;
    NSPoint c = NSMakePoint(NSMidX(rect), NSMidY(rect));
    CGFloat r = NSWidth(rect)/2 - .84;
    CGFloat wet = wash*wash*(3-2*wash);
    if (wet > 0)
        [pigments[i] drawInRect:NSInsetRect(rect,-2,-2) fromRect:NSZeroRect
                     operation:NSCompositingOperationSourceOver fraction:wet];
    NSBezierPath *ring = Stroke(c,r,i,1);
    [ring appendBezierPath:Stroke(c,r,i,-1)];
    ring.windingRule = NSWindingRuleEvenOdd;
    [[NSColor colorWithSRGBRed:.18 green:.095 blue:.046 alpha:.94] setFill];
    [ring fill];
}

- (void)drawRect:(NSRect)dirty {
    NSRectFillUsingOperation(dirty,NSCompositingOperationClear);
    NSRect b = self.bounds;
    if (titleOnly) {
        // Crop the top of the sheet at the same scale as the game below.
        NSRect src = NSMakeRect(0, 0, _paper.size.width, _paper.size.height);
        CGFloat band = NSHeight(src)*NSHeight(b)/MAX(NSHeight(b), NSHeight(self.window.screen.frame));
        src.origin.y = NSHeight(src)-band;
        src.size.height = band;
        [_paper drawInRect:b fromRect:src operation:NSCompositingOperationSourceOver fraction:1];
        [[NSColor colorWithSRGBRed:.20 green:.095 blue:.035 alpha:.26] setFill];
        NSRectFillUsingOperation(NSMakeRect(0,0,NSWidth(b),.6), NSCompositingOperationSourceOver);
        for (int i=0; i<3; ++i) [self drawCircle:i];
        return;
    }
    NSRect inside = NSMakeRect(Rim,Rim,NSWidth(b)-2*Rim,NSHeight(b)-titleHeight-Rim);
    bool drawOpening = NSIntersectsRect(dirty,NSInsetRect(inside,-2,-2));
    [NSGraphicsContext saveGraphicsState];
    if (drawOpening) {
        NSBezierPath *paper = [NSBezierPath bezierPathWithRect:b];
        [paper appendBezierPath:tear];
        paper.windingRule = NSWindingRuleEvenOdd;
        [NSGraphicsContext saveGraphicsState];
        NSShadow *shadow = [[NSShadow alloc] init];
        shadow.shadowColor = [NSColor colorWithSRGBRed:.14 green:.067 blue:.025 alpha:.32];
        shadow.shadowBlurRadius = 3;
        shadow.shadowOffset = NSMakeSize(0,-.55);
        [shadow set];
        [[NSColor colorWithSRGBRed:.84 green:.73 blue:.59 alpha:1] setFill];
        [paper fill];
        [NSGraphicsContext restoreGraphicsState];
        [paper addClip];
    }
    [_paper drawInRect:b];
    [NSGraphicsContext restoreGraphicsState];
    if (drawOpening) {
        [[NSColor colorWithSRGBRed:.20 green:.095 blue:.035 alpha:.59] setStroke];
        tear.lineWidth = .58;
        [tear stroke];
    }
    [self drawEdges:b];
    for (int i=0; i<3; ++i) if (NSIntersectsRect(dirty,circles[i])) [self drawCircle:i];
}

- (void)fit {
    NSWindow *w = self.window;
    self.hidden = (w.styleMask & NSWindowStyleMaskFullScreen) != 0;
    CALayer *root = self.superview.layer;
    if (self.hidden) {
        if (root.mask == silhouette) root.mask = nil;
        [timer invalidate];
        timer = nil;
        wash = target = 0;
        return;
    }
    self.frame = self.superview.bounds;
    [self prepareEdges];
    // One mask for the paper and the game below, with no second radius.
    if (root.mask != silhouette) root.mask = silhouette;
    NSRect game = self.bounds;
    game.size.height = MAX(1, NSHeight(game)-titleHeight);
    if (!NSEqualRects(w.contentView.frame, game)) w.contentView.frame = game;
    bool changed = false;
    for (int i=0; i<3; ++i) {
        NSRect rect = NSOffsetRect(positions[i],0,NSHeight(self.bounds));
        if (NSEqualRects(rect,circles[i])) continue;
        circles[i] = rect;
        self.subviews[i].frame = rect;
        self.needsDisplay = YES;
        changed = true;
    }
    if (changed) [self updateTrackingAreas];
}

- (void)titleMoved:(NSNotification *)note { UpdateTitleShadow(); }

// Travel with AppKit's sliding title bar. This view paints only. The real
// buttons underneath retain their targets, menus and accessibility actions.
- (void)fitTitle:(NSWindow *)window {
    NSView *bar = [window standardWindowButton:NSWindowCloseButton].superview;
    NSView *host = bar.superview;
    if (!host || NSIsEmptyRect(bar.frame) || NSHeight(bar.frame) >= NSHeight(window.contentView.bounds)) return;
    titleOnly = YES;
    self.frame = bar.frame;
    if (self.superview != host) {
        self.wantsLayer = YES;
        self.layer.zPosition = 1;
        self.autoresizingMask = NSViewWidthSizable | NSViewHeightSizable;
        [host addSubview:self positioned:NSWindowAbove relativeTo:bar];
        // AppKit moves both the toolbar window and its title container as it
        // slides. Follow those changes even while the game loop is paused.
        NSNotificationCenter *events = NSNotificationCenter.defaultCenter;
        [events removeObserver:self name:NSViewFrameDidChangeNotification object:nil];
        [events removeObserver:self name:NSWindowDidMoveNotification object:nil];
        [events addObserver:self selector:@selector(titleMoved:) name:NSViewFrameDidChangeNotification object:host];
        [events addObserver:self selector:@selector(titleMoved:) name:NSWindowDidMoveNotification object:host.window];
    }
    for (int i=0; i<3; i++) {
        NSButton *button = [window standardWindowButton:Kinds[i]];
        NSRect rect = [button convertRect:button.bounds toView:self];
        if (!NSEqualSizes(circles[i].size,rect.size) && !NSIsEmptyRect(rect))
            pigments[i] = Watercolour(i,NSWidth(rect)/2);
        circles[i] = rect;
    }
    [self updateTrackingAreas];
    self.needsDisplay = YES;
}

- (void)updateTrackingAreas {
    [super updateTrackingAreas];
    for (NSTrackingArea *area in self.trackingAreas)
        if (area.owner == self) [self removeTrackingArea:area];
    for (NSRect rect : circles) {
        if (NSIsEmptyRect(rect)) continue;
        [self addTrackingArea:[[NSTrackingArea alloc] initWithRect:rect
            options:NSTrackingActiveAlways|NSTrackingMouseEnteredAndExited owner:self userInfo:nil]];
    }
}
@end

static PGPaper *frame;
static PGPaper *fullscreenTitle;
static NSSize fullscreenArea;
static bool explicitLaunchSize;
static bool centerOnLaunch;

// The fullscreen title slides in a separate, tightly clipped AppKit window.
// Draw its shadow on the game surface, following the actual bottom edge.
static __weak NSWindow *fullscreenPlayer;
static CAGradientLayer *titleShadow;

static void UpdateTitleShadow() {
    NSWindow *bar = fullscreenTitle.window;
    NSWindow *player = fullscreenPlayer;
    NSView *host = player.contentView.superview;
    CGFloat reveal = 0;
    if (host && bar.visible && bar.alphaValue > 0 && !fullscreenTitle.hiddenOrHasHiddenAncestor) {
        NSRect title = [bar convertRectToScreen:[fullscreenTitle convertRect:fullscreenTitle.bounds toView:nil]];
        reveal = NSMaxY(player.frame) - NSMinY(title);
    }
    if (reveal <= 0) {
        if (titleShadow.superlayer) [titleShadow removeFromSuperlayer];
        return;
    }

    const CGFloat depth = 14;
    NSRect rect = NSMakeRect(NSMinX(host.bounds), NSMaxY(host.bounds)-reveal-depth, NSWidth(host.bounds), depth);
    if (host.isFlipped) rect.origin.y = NSMinY(host.bounds)+reveal;
    float opacity = bar.alphaValue * MIN(1, reveal / depth);
    if (titleShadow.superlayer == host.layer && titleShadow.opacity == opacity &&
        CGRectEqualToRect(titleShadow.frame,rect)) return;
    [CATransaction begin];
    [CATransaction setDisableActions:YES];
    if (!titleShadow) {
        titleShadow = [CAGradientLayer layer];
        titleShadow.zPosition = 2;
        titleShadow.colors = @[(__bridge id)[NSColor colorWithWhite:0 alpha:.32].CGColor,
            (__bridge id)[NSColor colorWithWhite:0 alpha:.12].CGColor, (__bridge id)NSColor.clearColor.CGColor];
        titleShadow.locations = @[@0, @.35, @1];
    }
    titleShadow.startPoint = CGPointMake(.5, host.isFlipped ? 0 : 1);
    titleShadow.endPoint = CGPointMake(.5, host.isFlipped ? 1 : 0);
    titleShadow.frame = rect;
    titleShadow.opacity = opacity;
    if (titleShadow.superlayer != host.layer) [host.layer addSublayer:titleShadow];
    [CATransaction commit];
}

static NSImage *WindowPaper() {
    return frame.paper ?: [[NSImage alloc] initWithContentsOfFile:[NSBundle.mainBundle pathForResource:@"WindowPaper" ofType:@"png"]];
}

// AppKit and Unity's player loop run on the main thread. Preserve the location
// of each button edge, even for a trackpad tap completed between two frames.
enum MenuEvent { Press = 1, Release = 2, Escape = 4 };
static int menuEvents;
static CGPoint pressedAt, releasedAt;
static bool handlesEscape;

extern "C" int PGReadMenuInput(int wantsEscape, float *down, float *up) {
    handlesEscape = wantsEscape != 0;
    int events = menuEvents;
    menuEvents = 0;
    down[0] = pressedAt.x;
    down[1] = pressedAt.y;
    up[0] = releasedAt.x;
    up[1] = releasedAt.y;
    return events;
}

static NSEvent *MenuInput(NSEvent *event) {
    NSWindow *window = event.window;
    NSView *view = window.contentView;
    if (!window.isKeyWindow || ![view.layer isKindOfClass:CAMetalLayer.class]) return event;
    if (event.type == NSEventTypeKeyDown) {
        // AppKit otherwise uses Escape to leave the fullscreen Space before
        // the game can close the active sheet or return to the deck.
        if (!handlesEscape || event.keyCode != 53 ||
            (event.modifierFlags & (NSEventModifierFlagCommand | NSEventModifierFlagControl | NSEventModifierFlagOption)))
            return event;
        if (!event.isARepeat) menuEvents |= Escape;
        return nil;
    }
    NSRect bounds = view.bounds;
    if (NSIsEmptyRect(bounds)) return event;
    NSPoint p = [view convertPoint:event.locationInWindow fromView:nil];
    // The paper title bar is outside the drawable. Normalise in the content
    // view so Retina backing pixels and fullscreen display points both work.
    p.x = (p.x - NSMinX(bounds)) / NSWidth(bounds);
    p.y = (p.y - NSMinY(bounds)) / NSHeight(bounds);
    if (view.isFlipped) p.y = 1 - p.y;
    if (event.type == NSEventTypeLeftMouseDown) {
        pressedAt = p;
        menuEvents |= Press;
    } else {
        releasedAt = p;
        menuEvents |= Release;
    }
    return event; // Still deliver every mouse event to Unity and the title bar.
}

static void AllowTitleReveal() {
    // Unity can reapply HideMenuBar after entering fullscreen or regaining
    // focus. Let AppKit reveal the native title bar with the menu bar.
    NSApplicationPresentationOptions options = NSApp.presentationOptions;
    if ((options & NSApplicationPresentationFullScreen) && (options & NSApplicationPresentationHideMenuBar))
        NSApp.presentationOptions = (options & ~NSApplicationPresentationHideMenuBar) |
            NSApplicationPresentationAutoHideMenuBar;
}

// Consume the window's settled size once. The native green button, a change
// of display and F11 can all change the drawable without a menu click.
extern "C" int PGFullscreenArea(int *width, int *height) {
    AllowTitleReveal();
    if (explicitLaunchSize || fullscreenArea.width <= 0 || fullscreenArea.height <= 0) return 0;
    *width = (int)round(fullscreenArea.width);
    *height = (int)round(fullscreenArea.height);
    fullscreenArea = {};
    return 1;
}

static BOOL CanFocus(NSWindow *, SEL) { return YES; }
static BOOL GameCanMoveWindow(NSView *, SEL) { return NO; }

static void FitPlayer(NSNotification *notification) {
    NSWindow *w = notification.object;
    static bool fitting = false;
    // Unity first positions the window before showing it. Subsequent moves
    // need no layout. Display and backing-scale changes have their own events.
    if (!centerOnLaunch && frame.window == w && [notification.name isEqualToString:NSWindowDidMoveNotification]) return;
    if (fitting || ![w.contentView.layer isKindOfClass:CAMetalLayer.class] ||
        !w.contentView.superview || w.class == NSWindow.class) return;
    fitting = true;
    if ([notification.name isEqualToString:NSWindowDidExitFullScreenNotification])
        explicitLaunchSize = false;
    if (w.styleMask & NSWindowStyleMaskFullScreen) {
        bool entered = [notification.name isEqualToString:NSWindowDidEnterFullScreenNotification];
        if (entered) {
            // Unity also sets its presentation options during this notification.
            dispatch_async(dispatch_get_main_queue(), ^{ AllowTitleReveal(); });
            fullscreenPlayer = w;
            centerOnLaunch = false;
            fullscreenTitle = [[PGPaper alloc] initWithFrame:NSZeroRect];
            fullscreenTitle.paper = WindowPaper();
        }
        if (fullscreenTitle.paper) {
            [fullscreenTitle fitTitle:w];
            UpdateTitleShadow();
        }
        if (entered || [notification.name isEqualToString:NSWindowDidResizeNotification] ||
            [notification.name isEqualToString:NSWindowDidChangeScreenNotification])
            fullscreenArea = w.contentView.bounds.size;
    } else {
        [titleShadow removeFromSuperlayer];
        titleShadow = nil;
        fullscreenPlayer = nil;
        [fullscreenTitle removeFromSuperview];
        fullscreenTitle = nil;
        fullscreenArea = {};
    }
    if ((w.styleMask & NSWindowStyleMaskTitled) && !(w.styleMask & NSWindowStyleMaskFullScreen)) {
        if (!frame) {
            frame = [[PGPaper alloc] initWithFrame:w.contentView.superview.bounds];
            [frame measure:w];
            frame.paper = WindowPaper();
            frame.wantsLayer = YES;
            frame.layer.zPosition = 1;
            frame.autoresizingMask = NSViewWidthSizable|NSViewHeightSizable;
            frame.layerContentsRedrawPolicy = NSViewLayerContentsRedrawDuringViewResize;
        }
        // The system clips titled windows outside the layer tree. Keep the
        // Unity window focusable when we remove that mask, without changing
        // NSWindow itself or replacing any method implemented by the player.
        for (SEL key : { @selector(canBecomeKeyWindow), @selector(canBecomeMainWindow) })
            class_addMethod(w.class,key,(IMP)CanFocus,method_getTypeEncoding(class_getInstanceMethod(NSWindow.class,key)));
        // The requested outer size already includes our title bar.
        NSRect box = [w contentRectForFrameRect:w.frame];
        w.styleMask &= ~NSWindowStyleMaskTitled;
        w.movable = YES;
        // Let AppKit register the drag region with WindowServer before the
        // splash fades. Starting a drag needn't wait for Unity's first frame.
        // The transparent player view inherits YES from NSView. Exclude its
        // rectangle just like the three buttons, leaving only the title strip.
        SEL drag = @selector(mouseDownCanMoveWindow);
        if (w.contentView.class != NSView.class)
            class_addMethod(w.contentView.class,drag,(IMP)GameCanMoveWindow,
                method_getTypeEncoding(class_getInstanceMethod(NSView.class,drag)));
        w.movableByWindowBackground = !w.contentView.mouseDownCanMoveWindow;
        w.opaque = NO;
        w.backgroundColor = NSColor.clearColor;
        [w setFrame:box display:NO];
    }
    NSView *host = w.contentView.superview;
    if (!frame) {
        fitting = false;
        return;
    }
    // Unity restores the previous origin as the window becomes visible.
    // Correct it once, after fitting the paper, before the first drag.
    if (centerOnLaunch && w.visible && w.screen && !(w.styleMask & NSWindowStyleMaskFullScreen)) {
        centerOnLaunch = false;
        NSRect screen = w.screen.frame, usable = w.screen.visibleFrame;
        CGFloat width = NSWidth(w.frame), height = NSHeight(w.frame);
        CGFloat x = round(NSMidX(screen) - width/2);
        CGFloat y = round(NSMidY(screen) - height/2);
        [w setFrameOrigin:NSMakePoint(MAX(NSMinX(usable), MIN(x, NSMaxX(usable)-width)),
                                     MIN(NSMaxY(usable)-height, MAX(y, NSMinY(usable))))];
    }
    if (frame.superview != host) [host addSubview:frame positioned:NSWindowAbove relativeTo:nil];
    [frame fit];
    if (!w.visible && !frame.hidden) [frame displayIfNeeded];
    fitting = false;
}

// Fullscreen renders one pixel per display point. Windowed rendering stays
// Retina sharp, with the standard title bar included in the requested height.
extern "C" void PGDisplaySize(int fullscreen, int *width, int *height) {
    NSScreen *screen = NSScreen.mainScreen;
    NSWindow *window = nil;
    for (NSWindow *w in NSApp.windows)
        if ([w.contentView.layer isKindOfClass:CAMetalLayer.class] && w.screen) {
            screen = w.screen;
            window = w;
            break;
        }
    static NSSize lastWindow = {};
    if (fullscreen && window && !(window.styleMask & NSWindowStyleMaskFullScreen))
        lastWindow = window.frame.size;
    NSRect box = screen.frame;
    CGFloat scale = 1;
    if (fullscreen) {
        // Before the transition AppKit reserves the camera housing strip.
        // Once fullscreen, use the view itself including any display scaling.
        NSEdgeInsets safe = screen.safeAreaInsets;
        box.size.width -= safe.left+safe.right;
        box.size.height -= safe.top+safe.bottom;
        if (window.styleMask & NSWindowStyleMaskFullScreen) box = window.contentView.bounds;
    } else {
        box.size.width = round(NSWidth(box)*.70);
        box.size.height = round(NSHeight(box)*.70);
        if (lastWindow.width > 0 && lastWindow.width <= NSWidth(screen.frame) &&
            lastWindow.height <= NSHeight(screen.frame)) box.size = lastWindow;
        scale = screen.backingScaleFactor;
    }
    *width = (int)round(NSWidth(box)*scale);
    *height = (int)round(NSHeight(box)*scale);
}

// The pinned Mac player's entry point forwards directly to UnityPlayer.dylib.
// Install observers before the first window is ordered onscreen. Waiting for
// scene initialization would expose the stock title bar while loading.
int PlayerMain(int argc, const char **argv);
int main(int argc, const char **argv) {
    char x[16],y[16];
    std::vector<const char *> parameters(argv,argv+argc);
    @autoreleasepool {
        NSArray *args = NSProcessInfo.processInfo.arguments;
        if (![args containsObject:@"-batchmode"] && ![args containsObject:@"-nographics"]) {
            [NSEvent addLocalMonitorForEventsMatchingMask:NSEventMaskKeyDown |
                NSEventMaskLeftMouseDown | NSEventMaskLeftMouseUp
                handler:^NSEvent *(NSEvent *event) { return MenuInput(event); }];
            [NSNotificationCenter.defaultCenter addObserverForName:NSWindowDidResignKeyNotification
                object:nil queue:nil usingBlock:^(NSNotification *note) { menuEvents = 0; }];
            // Size the first native window before Unity loads the first scene.
            explicitLaunchSize = [args containsObject:@"-screen-width"] || [args containsObject:@"-screen-height"];
            BOOL full = [NSUserDefaults.standardUserDefaults integerForKey:@"Screenmanager Fullscreen mode"] != 3;
            NSUInteger i = [args indexOfObject:@"-screen-fullscreen"];
            if (i != NSNotFound && i+1 < args.count) full = [args[i+1] boolValue];
            centerOnLaunch = !full;
            if (!explicitLaunchSize) {
                int width,height;
                PGDisplaySize(full, &width, &height);
                if (width>0 && height>0) {
                    snprintf(x,sizeof(x),"%d",width);
                    snprintf(y,sizeof(y),"%d",height);
                    parameters.insert(parameters.end(),{"-screen-width",x,"-screen-height",y});
                }
            }
            for (NSString *name in @[NSWindowDidMoveNotification, NSWindowDidResizeNotification,
                    NSWindowWillStartLiveResizeNotification, NSWindowDidBecomeKeyNotification,
                    NSWindowDidChangeScreenNotification, NSWindowDidChangeBackingPropertiesNotification,
                    NSWindowDidChangeOcclusionStateNotification,
                    NSWindowDidEnterFullScreenNotification, NSWindowDidExitFullScreenNotification]) {
                [NSNotificationCenter.defaultCenter addObserverForName:name object:nil queue:nil
                    usingBlock:^(NSNotification *note) { FitPlayer(note); }];
            }
        }
    }
    parameters.push_back(nullptr);
    return PlayerMain((int)parameters.size()-1,parameters.data());
}
